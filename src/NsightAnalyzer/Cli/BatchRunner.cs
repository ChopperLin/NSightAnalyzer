using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Operations;

namespace NsightAnalyzer.Cli;

internal static class BatchRunner
{
    private const int MaximumCommandsFileBytes = 128 * 1024;
    private const int MaximumCommands = 64;
    private static readonly HashSet<string> SharedWarningCodes = new(StringComparer.Ordinal)
    {
        "viewer.unsupported_version_pinned",
        "trace.shader_sample_scope_unverified",
        "wrapper.shader_sample_scope_unverified",
        "wrapper.shader_samples_are_attribution",
    };

    private sealed record BatchCommandSpec(string Id, string Operation, IReadOnlyList<string> Args);

    public static async Task<OperationResult> ExecuteAsync(ParsedCommand batchCommand)
    {
        var loaded = LoadSpecs(batchCommand.CommandsFile!);
        if (!loaded.IsSuccess)
        {
            return OperationResult.Failure(loaded.Error!);
        }

        var specs = loaded.Specs!;
        var deadline = Stopwatch.StartNew();
        var results = new List<BatchCommandResult>(specs.Count);
        var provenanceList = new List<FactProvenance>();
        var provenanceSet = new HashSet<FactProvenance>();
        var sharedWarnings = new List<OperationWarning>();
        var sharedWarningSet = new HashSet<OperationWarning>();
        var succeeded = 0;
        var failed = 0;
        var stoppedEarly = false;
        var viewerOpened = false;

        var sessionDisposition = "notOpened";
        try
        {
            foreach (var spec in specs)
            {
                var remainingMs = batchCommand.TimeoutMs -
                    (int)Math.Min(int.MaxValue, deadline.ElapsedMilliseconds);
                if (remainingMs <= 0)
                {
                    failed++;
                    results.Add(new(
                        spec.Id,
                        spec.Operation,
                        false,
                        Error: WithRecovery(spec.Operation, new(
                            ErrorCategory.Timeout,
                            "batch.timeout_exhausted",
                            "The batch operation exhausted its overall timeout before starting this command."))));
                    stoppedEarly = true;
                    break;
                }

                var subArgs = BuildSubArguments(batchCommand, spec, remainingMs);
                var parsed = CommandLine.Parse(subArgs);
                if (!parsed.IsSuccess)
                {
                    failed++;
                    results.Add(new(
                        spec.Id,
                        spec.Operation,
                        false,
                        Error: WithRecovery(spec.Operation, new(
                            ErrorCategory.InvalidInput,
                            "cli.arguments_invalid",
                            parsed.Error ?? "The batch command arguments are invalid."))));
                    if (batchCommand.StopOnError)
                    {
                        stoppedEarly = true;
                        break;
                    }
                    continue;
                }

                var subCommand = parsed.Command!;
                if (OperationRegistry.OpensViewer(subCommand.Operation))
                {
                    viewerOpened = true;
                }
                var rawResult = await OperationRegistry.ExecuteAsync(subCommand);
                rawResult = ResponseBudget.Fit(
                    subCommand.Operation, rawResult, subCommand.Detail, batchCommand.Compact);
                var projected = AgentResponseProjection.Apply(rawResult, subCommand.Detail);

                if (projected.Provenance is not null)
                {
                    foreach (var entry in projected.Provenance)
                    {
                        if (provenanceSet.Add(entry))
                        {
                            provenanceList.Add(entry);
                        }
                    }
                }

                List<OperationWarning>? itemWarnings = null;
                if (projected.Warnings is not null)
                {
                    foreach (var warning in projected.Warnings)
                    {
                        if (SharedWarningCodes.Contains(warning.Code))
                        {
                            if (sharedWarningSet.Add(warning))
                            {
                                sharedWarnings.Add(warning);
                            }
                        }
                        else
                        {
                            itemWarnings ??= [];
                            itemWarnings.Add(warning);
                        }
                    }
                }

                if (projected.IsSuccess)
                {
                    succeeded++;
                    results.Add(new(
                        spec.Id,
                        subCommand.Operation,
                        true,
                        Value: projected.Value,
                        Warnings: itemWarnings));
                }
                else
                {
                    failed++;
                    results.Add(new(
                        spec.Id,
                        subCommand.Operation,
                        false,
                        Error: WithRecovery(subCommand.Operation, projected.Error!),
                        Warnings: itemWarnings));
                    if (batchCommand.StopOnError)
                    {
                        stoppedEarly = true;
                        break;
                    }
                }
            }
        }
        finally
        {
            if (viewerOpened)
            {
                if (batchCommand.KeepSession)
                {
                    sessionDisposition = "kept";
                }
                else
                {
                    var closeTimeout = Math.Clamp(batchCommand.TimeoutMs, 5_000, 30_000);
                    var closed = await ViewerSessionCloseOperation.ExecuteAsync(
                        batchCommand.TracePath!,
                        batchCommand.ViewerPath,
                        closeTimeout);
                    sessionDisposition = closed.IsSuccess ? "closed" : "closeFailed";
                    if (!closed.IsSuccess)
                    {
                        sharedWarnings.Add(new(
                            "batch.session_close_failed",
                            closed.Error?.Message ?? "The Viewer session could not be closed at the end of batch execution."));
                    }
                }
            }
        }

        var value = new BatchValue(
            specs.Count,
            succeeded,
            failed,
            stoppedEarly,
            sessionDisposition,
            results);
        return OperationResult.Success(value, provenanceList, sharedWarnings);
    }

    private static string[] BuildSubArguments(
        ParsedCommand batch,
        BatchCommandSpec spec,
        int remainingMs)
    {
        var args = new List<string>(spec.Args.Count + 8) { spec.Operation };
        if (CommandLine.RequiresTracePath(spec.Operation))
        {
            args.Add(batch.TracePath!);
        }
        var hasViewer = false;
        var hasTimeout = false;
        var hasDetail = false;
        for (var i = 0; i < spec.Args.Count; i++)
        {
            var token = spec.Args[i];
            if (token == "--viewer") hasViewer = true;
            if (token == "--timeout-ms") hasTimeout = true;
            if (token == "--detail") hasDetail = true;
            args.Add(token);
        }
        if (!hasViewer && batch.ViewerPath is not null &&
            OperationRegistry.ParameterFor(spec.Operation, "--viewer") is not null)
        {
            args.Add("--viewer");
            args.Add(batch.ViewerPath);
        }
        if (!hasTimeout && OperationRegistry.ParameterFor(spec.Operation, "--timeout-ms") is not null)
        {
            args.Add("--timeout-ms");
            args.Add(Math.Min(remainingMs, ContractLimits.MaximumTimeoutMs)
                .ToString(CultureInfo.InvariantCulture));
        }
        if (!hasDetail && batch.Detail &&
            OperationRegistry.ParameterFor(spec.Operation, "--detail") is not null)
        {
            args.Add("--detail");
        }
        return args.ToArray();
    }

    private static OperationError WithRecovery(string operation, OperationError error) =>
        error.Recovery is null
            ? error with { Recovery = ErrorRecoveryPolicy.For(operation, error) }
            : error;

    private static (bool IsSuccess, IReadOnlyList<BatchCommandSpec>? Specs, OperationError? Error)
        LoadSpecs(string commandsFile)
    {
        string raw;
        try
        {
            if (commandsFile == "-")
            {
                using var reader = new StreamReader(Console.OpenStandardInput());
                raw = reader.ReadToEnd();
                if (System.Text.Encoding.UTF8.GetByteCount(raw) > MaximumCommandsFileBytes)
                {
                    return (false, null, new(
                        ErrorCategory.InvalidInput,
                        "batch.commands_too_large",
                        $"Batch commands payload exceeds {MaximumCommandsFileBytes} bytes."));
                }
            }
            else
            {
                var file = new FileInfo(commandsFile);
                if (!file.Exists)
                {
                    return (false, null, new(
                        ErrorCategory.NotFound,
                        "batch.commands_file_not_found",
                        "The batch commands JSON file was not found.",
                        commandsFile));
                }
                if (file.Length is <= 0 or > MaximumCommandsFileBytes)
                {
                    return (false, null, new(
                        ErrorCategory.InvalidInput,
                        "batch.commands_too_large",
                        $"Batch commands file must be between 1 and {MaximumCommandsFileBytes} bytes."));
                }
                raw = File.ReadAllText(commandsFile);
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (false, null, new(
                ErrorCategory.Unavailable,
                "batch.commands_file_unreadable",
                "The batch commands file could not be read.",
                exception.GetType().Name));
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("commands", out var commandsElement) ||
                commandsElement.ValueKind != JsonValueKind.Array)
            {
                return (false, null, new(
                    ErrorCategory.InvalidInput,
                    "batch.commands_invalid",
                    "Batch input must be a JSON object with a 'commands' array."));
            }

            var count = commandsElement.GetArrayLength();
            if (count is < 1 or > MaximumCommands)
            {
                return (false, null, new(
                    ErrorCategory.InvalidInput,
                    "batch.commands_count_invalid",
                    $"Batch commands must contain 1 to {MaximumCommands} items."));
            }

            var specs = new List<BatchCommandSpec>(count);
            var index = 0;
            foreach (var item in commandsElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("operation", out var opElement) ||
                    opElement.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(opElement.GetString()))
                {
                    return (false, null, new(
                        ErrorCategory.InvalidInput,
                        "batch.command_invalid",
                        $"Batch item {index} requires a non-empty string 'operation'."));
                }
                var operation = opElement.GetString()!;
                if (operation is "batch" or "viewer-session.open" or "viewer-session.close" ||
                    operation.StartsWith("capture.", StringComparison.Ordinal))
                {
                    return (false, null, new(
                        ErrorCategory.InvalidInput,
                        "batch.operation_forbidden",
                        $"Operation '{operation}' cannot be executed inside GPU Trace batch mode."));
                }
                var id = item.TryGetProperty("id", out var idElement) &&
                    idElement.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(idElement.GetString())
                    ? idElement.GetString()!
                    : $"cmd-{index}";
                if (id.Length > 120)
                {
                    return (false, null, new(
                        ErrorCategory.InvalidInput,
                        "batch.command_id_invalid",
                        $"Batch item {index} id must be at most 120 characters."));
                }
                var argList = new List<string>();
                if (item.TryGetProperty("args", out var argsElement))
                {
                    if (argsElement.ValueKind != JsonValueKind.Array)
                    {
                        return (false, null, new(
                            ErrorCategory.InvalidInput,
                            "batch.command_args_invalid",
                            $"Batch item {index} 'args' must be an array of strings."));
                    }
                    foreach (var arg in argsElement.EnumerateArray())
                    {
                        if (arg.ValueKind != JsonValueKind.String)
                        {
                            return (false, null, new(
                                ErrorCategory.InvalidInput,
                                "batch.command_args_invalid",
                                $"Batch item {index} 'args' entries must be strings."));
                        }
                        var value = arg.GetString()!;
                        if (value is "--workspace" or "--pretty" or "--compact" or "--session-idle-timeout-ms")
                        {
                            return (false, null, new(
                                ErrorCategory.InvalidInput,
                                "batch.command_option_forbidden",
                                $"Batch item {index} cannot override '{value}'; set it on the outer batch command."));
                        }
                        argList.Add(value);
                    }
                }
                specs.Add(new(id, operation, argList));
                index++;
            }
            return (true, specs, null);
        }
        catch (JsonException exception)
        {
            return (false, null, new(
                ErrorCategory.InvalidInput,
                "batch.commands_json_invalid",
                "Batch commands input is not valid UTF-8 JSON.",
                exception.Message));
        }
    }
}
