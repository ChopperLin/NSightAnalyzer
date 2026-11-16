using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal enum CaptureReplayMetadataMode
{
    Info,
    Functions,
    Objects,
}

internal sealed class CaptureReplayRun : IDisposable
{
    public CaptureReplayRun(
        JsonDocument document,
        CaptureReplayTarget target,
        string sourceSchema,
        bool hasDiagnostics)
    {
        Document = document;
        Target = target;
        SourceSchema = sourceSchema;
        HasDiagnostics = hasDiagnostics;
    }

    public JsonDocument Document { get; }
    public CaptureReplayTarget Target { get; }
    public string SourceSchema { get; }
    public bool HasDiagnostics { get; }

    public void Dispose() => Document.Dispose();
}

internal sealed record CaptureReplayRunResult(
    CaptureReplayRun? Run,
    OperationError? Error)
{
    public bool IsSuccess => Run is not null;
}

internal static class CaptureReplayMetadataRunner
{
    public const string SupportLevel = "officialVersionPinnedCli";

    private const int VersionOutputLimit = 16 * 1024;
    private const int InfoOutputLimit = 8 * 1024 * 1024;
    private const int FunctionOutputLimit = 64 * 1024 * 1024;
    private const int ObjectOutputLimit = 128 * 1024 * 1024;
    private const int DiagnosticOutputLimit = 256 * 1024;

    internal static async Task<CaptureReplayRunResult> RunAsync(
        CaptureArtifact artifact,
        CaptureReplayMetadataMode mode,
        string? replayerPathOverride,
        int timeoutMs)
    {
        string replayerPath;
        try
        {
            replayerPath = CaptureReplayTargets.ResolveReplayerPath(replayerPathOverride);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ErrorCategory.InvalidInput, "capture.replayer_path_invalid",
                "The ngfx-replay.exe path is invalid.", exception.GetType().Name);
        }

        if (!File.Exists(replayerPath))
        {
            return Fail(ErrorCategory.Unavailable, "capture.replayer_not_found",
                "The exact fixture-verified ngfx-replay.exe was not found.", replayerPath);
        }
        try
        {
            if (!CaptureReplayTargets.MatchesFileVersion(replayerPath))
            {
                return Fail(ErrorCategory.AdapterMismatch, "capture.replayer_file_version_mismatch",
                    "The Graphics Capture replayer file version is not the admitted 2026.2 build.");
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail(ErrorCategory.Unavailable, "capture.replayer_unreadable",
                "The Graphics Capture replayer metadata could not be read.",
                exception.GetType().Name);
        }

        var target = CaptureReplayTargets.Verified2026_2;
        var stopwatch = Stopwatch.StartNew();
        var baselineCrashReporters = SnapshotCrashReporterIds(replayerPath);
        var invokedProcessIds = new List<int>(2);

        try
        {

        var version = await InvokeAsync(
            replayerPath, ["--version"], Remaining(timeoutMs, stopwatch),
            VersionOutputLimit, DiagnosticOutputLimit);
        if (version.ProcessId is { } versionPid) invokedProcessIds.Add(versionPid);
        if (version.TimedOut)
        {
            return Fail(ErrorCategory.Timeout, "capture.replayer_version_timeout",
                "Validating the Graphics Capture replayer exceeded the timeout.",
                $"timeoutMs={timeoutMs}");
        }
        if (version.StartError is not null)
        {
            return Fail(ErrorCategory.Unavailable, "capture.replayer_start_failed",
                "The Graphics Capture replayer could not be started.", version.StartError);
        }
        if (version.ExitCode != 0 || version.StdoutTruncated || version.StderrTruncated ||
            !string.Equals(version.Stdout.Trim(), target.VersionOutput, StringComparison.Ordinal))
        {
            return Fail(ErrorCategory.AdapterMismatch, "capture.replayer_runtime_mismatch",
                "The Graphics Capture replayer runtime is not the exact admitted version/build/SKU.",
                $"expected={target.VersionOutput}; exitCode={version.ExitCode}");
        }

        var hasDiagnostics = !string.IsNullOrWhiteSpace(version.Stderr);
        if (mode != CaptureReplayMetadataMode.Info)
        {
            var preflight = await InvokeAsync(
                replayerPath, ["--metadata", artifact.FullPath], Remaining(timeoutMs, stopwatch),
                InfoOutputLimit, DiagnosticOutputLimit);
            if (preflight.ProcessId is { } preflightPid) invokedProcessIds.Add(preflightPid);
            if (preflight.TimedOut)
            {
                return Fail(ErrorCategory.Timeout, "capture.metadata_timeout",
                    "The Graphics Capture completeness preflight exceeded the timeout.",
                    $"timeoutMs={timeoutMs}");
            }
            if (preflight.StartError is not null)
            {
                return Fail(ErrorCategory.Unavailable, "capture.replayer_start_failed",
                    "The Graphics Capture replayer could not be started.", preflight.StartError);
            }
            if (preflight.StdoutTruncated || preflight.StderrTruncated)
            {
                return Fail(ErrorCategory.Unavailable, "capture.metadata_output_too_large",
                    "The bounded Graphics Capture completeness metadata was incomplete.",
                    $"outputLimit={InfoOutputLimit}");
            }
            if (preflight.ExitCode != 0)
            {
                return Fail(ErrorCategory.Unavailable, "capture.metadata_failed",
                    "The Graphics Capture completeness metadata could not be decoded.",
                    $"exitCode={preflight.ExitCode}");
            }
            hasDiagnostics |= !string.IsNullOrWhiteSpace(preflight.Stderr);
            try
            {
                using var preflightDocument = JsonDocument.Parse(preflight.Stdout,
                    new JsonDocumentOptions { MaxDepth = 64 });
                var root = preflightDocument.RootElement;
                if (CaptureMetadataProjection.ProjectHasUnsupportedOperations(root))
                {
                    return Fail(ErrorCategory.Unavailable, "capture.unsupported_operations",
                        "The capture declares unsupported operations, so a complete function/object catalog cannot be guaranteed.");
                }
            }
            catch (CaptureMetadataSchemaException exception)
            {
                return Fail(ErrorCategory.AdapterMismatch, "capture.metadata_schema_mismatch",
                    "The Graphics Capture completeness metadata does not match schema 1.",
                    exception.Message);
            }
            catch (JsonException exception)
            {
                return Fail(ErrorCategory.AdapterMismatch, "capture.metadata_schema_mismatch",
                    "The Graphics Capture completeness metadata is invalid JSON.",
                    exception.GetType().Name);
            }
        }

        var (argument, sourceSchema, outputLimit, expectedKind) = Mode(mode);
        var remaining = Remaining(timeoutMs, stopwatch);
        if (remaining <= 0)
        {
            return Fail(ErrorCategory.Timeout, "capture.metadata_timeout",
                "The Graphics Capture metadata request exhausted its timeout before decoding.",
                $"timeoutMs={timeoutMs}");
        }
        var output = await InvokeAsync(
            replayerPath, [argument, artifact.FullPath], remaining,
            outputLimit, DiagnosticOutputLimit);
        if (output.ProcessId is { } outputPid) invokedProcessIds.Add(outputPid);
        if (output.TimedOut)
        {
            return Fail(ErrorCategory.Timeout, "capture.metadata_timeout",
                "The Graphics Capture metadata request exceeded the timeout.",
                $"timeoutMs={timeoutMs}");
        }
        if (output.StartError is not null)
        {
            return Fail(ErrorCategory.Unavailable, "capture.replayer_start_failed",
                "The Graphics Capture replayer could not be started.", output.StartError);
        }
        if (output.StdoutTruncated || output.StderrTruncated)
        {
            return Fail(ErrorCategory.Unavailable, "capture.metadata_output_too_large",
                "The bounded Graphics Capture metadata output was incomplete.",
                $"mode={mode}; outputLimit={outputLimit}");
        }
        if (output.ExitCode != 0)
        {
            return Fail(ErrorCategory.Unavailable, "capture.metadata_failed",
                "The Graphics Capture replayer could not decode the requested metadata.",
                $"mode={mode}; exitCode={output.ExitCode}");
        }
        if (!CaptureArtifactReader.MatchesSnapshot(artifact))
        {
            return Fail(ErrorCategory.Unavailable, "capture.file_changed",
                "The Graphics Capture file changed during metadata retrieval.");
        }

        var unexpectedCrashReporters = FindUnexpectedCrashReporters(
            baselineCrashReporters, replayerPath, invokedProcessIds);
        if (unexpectedCrashReporters.Count > 0)
        {
            foreach (var process in unexpectedCrashReporters)
            {
                try { process.Kill(true); }
                catch (Exception exception) when (
                    exception is InvalidOperationException or Win32Exception or NotSupportedException) { }
                finally { process.Dispose(); }
            }
            return Fail(ErrorCategory.Unavailable, "capture.replayer_crash_reporter",
                "The metadata request spawned an unexpected CrashReporter.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(output.Stdout, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 64,
            });
        }
        catch (JsonException exception)
        {
            return Fail(ErrorCategory.AdapterMismatch, "capture.metadata_schema_mismatch",
                "The Graphics Capture replayer returned invalid JSON.",
                exception.GetType().Name);
        }
        if (document.RootElement.ValueKind != expectedKind)
        {
            document.Dispose();
            return Fail(ErrorCategory.AdapterMismatch, "capture.metadata_schema_mismatch",
                "The Graphics Capture replayer returned an unexpected JSON root.",
                $"mode={mode}; expected={expectedKind}");
        }

        return new(new(document, target, sourceSchema,
            hasDiagnostics || !string.IsNullOrWhiteSpace(output.Stderr)), null);
        }
        finally
        {
            CleanupUnexpectedCrashReporters(
                baselineCrashReporters, replayerPath, invokedProcessIds);
        }
    }

    internal static FactProvenance CreateProvenance(
        CaptureReplayRun run,
        CaptureArtifact artifact,
        string projection) =>
        new(
            "NVIDIA Nsight Graphics ngfx-replay metadata CLI",
            SupportLevel,
            run.Target.ProductVersion,
            run.Target.ProductBuild,
            run.Target.ProductSku,
            "notApplicable",
            "notApplicable",
            artifact.ArtifactIdentity,
            run.SourceSchema,
            projection,
            "offlineMetadata");

    internal static IReadOnlyList<OperationWarning> Warnings(CaptureReplayRun run) =>
        run.HasDiagnostics
            ? [new("capture.replayer_diagnostics",
                "ngfx-replay emitted diagnostics while returning valid metadata; diagnostics were kept off stdout.")]
            : [];

    private static (string Argument, string SourceSchema, int OutputLimit, JsonValueKind ExpectedKind)
        Mode(CaptureReplayMetadataMode mode) => mode switch
        {
            CaptureReplayMetadataMode.Info =>
                ("--metadata", "ngfx-replay.metadata/v1", InfoOutputLimit, JsonValueKind.Object),
            CaptureReplayMetadataMode.Functions =>
                ("--metadata-functions", "ngfx-replay.metadata-functions/v1", FunctionOutputLimit, JsonValueKind.Array),
            CaptureReplayMetadataMode.Objects =>
                ("--metadata-objects", "ngfx-replay.metadata-objects/v1", ObjectOutputLimit, JsonValueKind.Array),
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };

    private static int Remaining(int timeoutMs, Stopwatch stopwatch) =>
        Math.Max(0, timeoutMs - checked((int)Math.Min(int.MaxValue, stopwatch.ElapsedMilliseconds)));

    private static async Task<ProcessOutput> InvokeAsync(
        string executable,
        IReadOnlyList<string> arguments,
        int timeoutMs,
        int stdoutLimit,
        int stderrLimit)
    {
        if (timeoutMs <= 0)
        {
            return new(null, -1, string.Empty, string.Empty, false, false, true, null);
        }
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

        Process? process = null;
        try
        {
            process = Process.Start(startInfo);
            if (process is null)
            {
                return new(null, -1, string.Empty, string.Empty, false, false, false,
                    "Process.Start returned null.");
            }
            var processId = process.Id;
            var stdout = ReadBoundedAsync(process.StandardOutput, stdoutLimit);
            var stderr = ReadBoundedAsync(process.StandardError, stderrLimit);
            using var cancellation = new CancellationTokenSource(timeoutMs);
            try
            {
                await process.WaitForExitAsync(cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                try { if (!process.HasExited) process.Kill(true); }
                catch (Exception exception) when (
                    exception is InvalidOperationException or Win32Exception or NotSupportedException) { }
                try { await process.WaitForExitAsync(); }
                catch (InvalidOperationException) { }
                var timedOutReads = await Task.WhenAll(stdout, stderr);
                return new(processId, -1,
                    timedOutReads[0].Text, timedOutReads[1].Text,
                    timedOutReads[0].Truncated, timedOutReads[1].Truncated, true, null);
            }
            var reads = await Task.WhenAll(stdout, stderr);
            return new(processId, process.ExitCode,
                reads[0].Text, reads[1].Text,
                reads[0].Truncated, reads[1].Truncated, false, null);
        }
        catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or UnauthorizedAccessException or IOException)
        {
            return new(process?.Id, -1, string.Empty, string.Empty,
                false, false, false, exception.GetType().Name);
        }
        finally
        {
            process?.Dispose();
        }
    }

    private static async Task<BoundedText> ReadBoundedAsync(
        StreamReader reader,
        int maximumCharacters)
    {
        var buffer = new char[8192];
        var text = new StringBuilder(Math.Min(maximumCharacters, 64 * 1024));
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer);
            if (read == 0) break;
            var remaining = maximumCharacters - text.Length;
            if (remaining > 0)
            {
                text.Append(buffer, 0, Math.Min(remaining, read));
            }
            if (read > remaining) truncated = true;
        }
        return new(text.ToString(), truncated);
    }

    private static HashSet<int> SnapshotCrashReporterIds(string replayerPath)
    {
        var expected = Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(replayerPath)!, "CrashReporter.exe"));
        var ids = new HashSet<int>();
        foreach (var process in Process.GetProcessesByName("CrashReporter"))
        {
            try
            {
                if (Path.GetFullPath(process.MainModule?.FileName ?? string.Empty)
                    .Equals(expected, StringComparison.OrdinalIgnoreCase))
                {
                    ids.Add(process.Id);
                }
            }
            catch (Exception exception) when (
                exception is Win32Exception or InvalidOperationException or NotSupportedException) { }
            finally { process.Dispose(); }
        }
        return ids;
    }

    private static List<Process> FindUnexpectedCrashReporters(
        IReadOnlySet<int> baseline,
        string replayerPath,
        IReadOnlyCollection<int> parentProcessIds)
    {
        var expected = Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(replayerPath)!, "CrashReporter.exe"));
        var result = new List<Process>();
        foreach (var process in Process.GetProcessesByName("CrashReporter"))
        {
            try
            {
                if (!baseline.Contains(process.Id) &&
                    parentProcessIds.Contains(ViewerProcessRelationships.ParentProcessId(process.Id) ?? -1) &&
                    Path.GetFullPath(process.MainModule?.FileName ?? string.Empty)
                        .Equals(expected, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(process);
                    continue;
                }
            }
            catch (Exception exception) when (
                exception is Win32Exception or InvalidOperationException or NotSupportedException) { }
            process.Dispose();
        }
        return result;
    }

    private static void CleanupUnexpectedCrashReporters(
        IReadOnlySet<int> baseline,
        string replayerPath,
        IReadOnlyCollection<int> parentProcessIds)
    {
        foreach (var process in FindUnexpectedCrashReporters(
                     baseline, replayerPath, parentProcessIds))
        {
            try { process.Kill(true); }
            catch (Exception exception) when (
                exception is InvalidOperationException or Win32Exception or NotSupportedException) { }
            finally { process.Dispose(); }
        }
    }

    private static CaptureReplayRunResult Fail(
        ErrorCategory category,
        string code,
        string message,
        string? detail = null) =>
        new(null, new(category, code, message, detail));

    private sealed record BoundedText(string Text, bool Truncated);
    private sealed record ProcessOutput(
        int? ProcessId,
        int ExitCode,
        string Stdout,
        string Stderr,
        bool StdoutTruncated,
        bool StderrTruncated,
        bool TimedOut,
        string? StartError);
}
