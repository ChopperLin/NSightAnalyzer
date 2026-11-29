using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal enum CaptureViewerProbeMode
{
    EventOutline,
    EventParameters,
    EventFacts,
    ObjectDetails,
    LiveTargetExport,
    LiveTargetPixel,
}

internal sealed class CaptureViewerProbeRun : IDisposable
{
    public CaptureViewerProbeRun(
        JsonDocument document,
        string outputPath,
        TimeSpan duration,
        string mode,
        CaptureViewerTarget target)
    {
        Document = document;
        OutputPath = outputPath;
        Duration = duration;
        Mode = mode;
        Target = target;
    }

    public JsonDocument Document { get; }
    public string OutputPath { get; }
    public TimeSpan Duration { get; }
    public string Mode { get; }
    public CaptureViewerTarget Target { get; }

    public void Dispose() => Document.Dispose();
}

internal sealed record CaptureViewerProbeRunResult(
    CaptureViewerProbeRun? Run,
    OperationError? Error,
    bool Recovered = false)
{
    public bool IsSuccess => Run is not null;
}

internal static class CaptureViewerProbeRunner
{
    public const string SupportLevel = "unsupportedVersionPinned";

    private const long MaximumRawOutputBytes = 32L * 1024 * 1024;
    private const long MaximumLiveExportBytes = 512L * 1024 * 1024;
    private static readonly HashSet<string> ProductSettingNames =
    [
        "EVENT_LIMIT",
        "EVENT_OFFSET",
        "EVENT_ORDINAL",
        "EVENT_PATH",
        "CAPTURE_FACT_FAMILY",
        "CAPTURE_OBJECT_SOURCE_ORDINAL",
        "CAPTURE_OBJECT_UID",
        "CAPTURE_OBJECT_UID_OCCURRENCE",
        "CAPTURE_OBJECT_NAME",
        "CAPTURE_OBJECT_TYPE",
        "CAPTURE_LIVE_CURRENT_TARGET_ROW",
        "CAPTURE_LIVE_PIXEL_X",
        "CAPTURE_LIVE_PIXEL_Y",
    ];

    public static async Task<CaptureViewerProbeRunResult> RunWithRecoveryAsync(
        CaptureArtifact artifact,
        CaptureViewerProbeMode mode,
        IReadOnlyDictionary<string, string> settings,
        string? viewerPathOverride,
        int timeoutMs)
    {
        var stopwatch = Stopwatch.StartNew();
        const int firstAttemptMaximumMs = 60_000;
        const int recoveryReserveMs = 40_000;
        var firstAttemptTimeout = timeoutMs >= firstAttemptMaximumMs + recoveryReserveMs
            ? firstAttemptMaximumMs
            : timeoutMs;
        var first = await RunAsync(
            artifact, mode, settings, viewerPathOverride, firstAttemptTimeout);
        if (first.IsSuccess || first.Error?.Code is not
                ("capture.viewer_crash_reporter_spawned" or
                 "capture.viewer_exit_nonzero" or
                 "capture.viewer_child_lingering" or
                 "capture.viewer_timeout" or
                 "capture.viewer_output_incomplete"))
        {
            return first;
        }
        var remaining = Remaining(timeoutMs, stopwatch);
        const int crashRecoveryQuietPeriodMs = 10_000;
        if (remaining <= crashRecoveryQuietPeriodMs + 10_000)
        {
            return first;
        }
        // A crashed or stalled Graphics Debugger helper can leave NVIDIA's private
        // transport teardown in progress after all owned processes are gone.
        // Immediate retries reproduce the same CrashReporter. The fixture
        // closes after this bounded quiet period.
        await Task.Delay(crashRecoveryQuietPeriodMs);
        remaining = Remaining(timeoutMs, stopwatch);
        var second = await RunAsync(
            artifact, mode, settings, viewerPathOverride, remaining);
        return second.IsSuccess
            ? second with { Recovered = true }
            : second;
    }

    public static async Task<CaptureViewerProbeRunResult> RunAsync(
        CaptureArtifact artifact,
        CaptureViewerProbeMode mode,
        IReadOnlyDictionary<string, string> settings,
        string? viewerPathOverride,
        int timeoutMs)
    {
        var stopwatch = Stopwatch.StartNew();
        string viewerPath;
        try
        {
            viewerPath = CaptureViewerTargets.ResolveViewerPath(viewerPathOverride);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ErrorCategory.InvalidInput, "capture.viewer_path_invalid",
                "The capture Viewer path is invalid.", exception.GetType().Name);
        }
        if (!File.Exists(viewerPath))
        {
            return Fail(ErrorCategory.Unavailable, "capture.viewer_not_found",
                "The exact fixture-verified Nsight Graphics Viewer was not found.", viewerPath);
        }
        try
        {
            if (!CaptureViewerTargets.MatchesFileVersion(viewerPath))
            {
                return Fail(ErrorCategory.AdapterMismatch, "capture.viewer_file_version_mismatch",
                    "The capture replay adapter only admits the exact 2026.2 Viewer build.");
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Fail(ErrorCategory.Unavailable, "capture.viewer_unreadable",
                "The capture Viewer file metadata could not be read.",
                exception.GetType().Name);
        }

        var target = CaptureViewerTargets.Verified2026_2;
        var viewerDirectory = Path.GetDirectoryName(viewerPath)!;
        var pluginPath = Path.Combine(viewerDirectory, "Plugins", "generic", "solidprobe.dll");
        if (!File.Exists(pluginPath))
        {
            return Fail(ErrorCategory.Unavailable, "capture.viewer_bridge_not_installed",
                "The pinned SolidProbe capture bridge is not installed in the exact Viewer.");
        }

        // The metadata preflight and a just-finished capture replay Viewer use
        // the same NVIDIA helper stack. Starting the next Viewer immediately
        // can race its teardown even after every process has exited. The real
        // fixture closes with this bounded transport-only quiet period.
        const int helperQuietPeriodMs = 1_500;
        if (Remaining(timeoutMs, stopwatch) <= helperQuietPeriodMs)
        {
            return Fail(ErrorCategory.Timeout, "capture.viewer_timeout",
                "The capture Viewer timeout is too short for the verified helper quiet period.",
                $"quietPeriodMs={helperQuietPeriodMs}; timeoutMs={timeoutMs}");
        }
        await Task.Delay(helperQuietPeriodMs);

        string runDirectory;
        string outputPath;
        string inputPath;
        string? liveExportPath = null;
        try
        {
            var runRoot = ViewerSessionTransport.ResolveRunRoot();
            var shortId = Guid.NewGuid().ToString("N")[..12];
            // The capture helper expands paths internally. Keep the isolated
            // directory deliberately short even though the visible input path
            // is still below Win32 MAX_PATH.
            runDirectory = Path.Combine(runRoot, $"cap-{shortId}");
            Directory.CreateDirectory(runDirectory);
            outputPath = Path.Combine(runDirectory, "bridge-output.json");
            inputPath = await PrepareInputCopyAsync(
                artifact, runDirectory, Remaining(timeoutMs, stopwatch));
            if (mode == CaptureViewerProbeMode.LiveTargetExport)
            {
                var artifactDirectory = Path.Combine(runDirectory, "artifacts");
                Directory.CreateDirectory(artifactDirectory);
                liveExportPath = Path.Combine(artifactDirectory, "current-target.png");
            }
        }
        catch (OperationCanceledException)
        {
            return Fail(ErrorCategory.Timeout, "capture.viewer_input_copy_timeout",
                "Copying the capture into the isolated Viewer run exceeded the timeout.",
                $"timeoutMs={timeoutMs}");
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or IOException or ArgumentException)
        {
            return Fail(ErrorCategory.Unavailable, "capture.viewer_run_directory_unavailable",
                "The isolated capture Viewer run could not be prepared.",
                exception.GetType().Name);
        }

        var requestId = Guid.NewGuid().ToString("N");
        var runStartedUtc = DateTime.UtcNow;
        var baselineProcesses = SnapshotProcessIds();
        Process? process = null;
        var viewerPid = -1;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = viewerPath,
                WorkingDirectory = viewerDirectory,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Normal,
                ErrorDialog = false,
            };
            startInfo.ArgumentList.Add(inputPath);
            startInfo.ArgumentList.Add("-plugin");
            startInfo.ArgumentList.Add("SolidProbe");
            ViewerProbeRunner.RemoveHighConfidenceSecrets(startInfo);
            startInfo.Environment["NSIGHT_SOLID_PROBE_OUTPUT"] = outputPath;
            startInfo.Environment["NSIGHT_SOLID_PROBE_MODE"] = ModeName(mode);
            startInfo.Environment["NSIGHT_SOLID_PROBE_WINDOW_MODE"] = "hidden";
            startInfo.Environment["NSIGHT_SOLID_PROBE_REQUEST_ID"] = requestId;
            startInfo.Environment["NSIGHT_SOLID_PROBE_REPORT_ID"] = artifact.ReportId;
            startInfo.Environment["NSIGHT_SOLID_PROBE_VERIFIED_HOST_TARGETS"] =
                JsonSerializer.Serialize(new[]
                {
                    new
                    {
                        applicationVersion = target.ApplicationVersion,
                        qtRuntimeVersion = target.QtRuntimeVersion,
                        qtCompileVersion = target.QtCompileVersion,
                        nsightVersion = target.NsightVersion,
                        nsightBuild = target.ProductBuild,
                        compatibilityProfile = target.CompatibilityProfile,
                    },
                });
            startInfo.Environment["NSIGHT_SOLID_PROBE_QUIT_WHEN_READY"] = "1";
            startInfo.Environment["NSIGHT_SOLID_PROBE_REQUEST_TIMEOUT_MS"] =
                Math.Max(1_000, Remaining(timeoutMs, stopwatch) - 1_000)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (mode == CaptureViewerProbeMode.LiveTargetExport)
            {
                startInfo.Environment["NSIGHT_SOLID_PROBE_CAPTURE_LIVE_EXPORT_PATH"] =
                    liveExportPath!;
                startInfo.Environment["NSIGHT_SOLID_PROBE_DIALOG_AUTO_PATH"] =
                    liveExportPath!;
            }
            foreach (var setting in settings)
            {
                if (!ProductSettingNames.Contains(setting.Key))
                {
                    return Fail(ErrorCategory.Internal, "capture.viewer_setting_invalid",
                        "The capture adapter attempted to use a non-product bridge setting.");
                }
                startInfo.Environment[$"NSIGHT_SOLID_PROBE_{setting.Key}"] = setting.Value;
            }

            try
            {
                process = ViewerDetachedProcessLauncher.Start(startInfo);
                viewerPid = process.Id;
            }
            catch (Exception exception) when (
                exception is Win32Exception or InvalidOperationException or ArgumentException)
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_start_failed",
                    "Nsight Graphics Viewer could not start Graphics Capture replay.",
                    exception is Win32Exception win32
                        ? $"Win32Exception({win32.NativeErrorCode})"
                        : exception.GetType().Name);
            }

            var remaining = Remaining(timeoutMs, stopwatch);
            if (remaining <= 0 || !await WaitForExitAsync(process, remaining))
            {
                TryKill(process);
                await CleanupRelatedHelpersAsync(
                    viewerDirectory, viewerPid, baselineProcesses);
                return Fail(ErrorCategory.Timeout, "capture.viewer_timeout",
                    "Graphics Capture replay exceeded the operation timeout.",
                    $"timeoutMs={timeoutMs}; run={runDirectory}");
            }
            var exitCode = process.ExitCode;
            await Task.Delay(500);
            var helpers = await CleanupRelatedHelpersAsync(
                viewerDirectory, viewerPid, baselineProcesses);
            if (helpers.Any(item => item.IsCrashReporter))
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_crash_reporter_spawned",
                    "Nsight Graphics Viewer spawned CrashReporter during Graphics Capture replay.",
                    $"count={helpers.Count(item => item.IsCrashReporter)}; run={runDirectory}");
            }
            if (helpers.Count > 0)
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_child_lingering",
                    "Graphics Capture replay left an analyzer-owned helper process after Viewer exit.",
                    $"count={helpers.Count}; run={runDirectory}");
            }
            if (exitCode != 0)
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_exit_nonzero",
                    "Nsight Graphics Viewer exited before completing Graphics Capture replay.",
                    $"exitCode={exitCode}; run={runDirectory}");
            }
            if (!CaptureArtifactReader.MatchesSnapshot(artifact))
            {
                return Fail(ErrorCategory.Unavailable, "capture.file_changed",
                    "The caller's Graphics Capture changed during replay.");
            }
            if (!File.Exists(outputPath))
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_output_missing",
                    "The expected capture Viewer bridge output was not written.",
                    $"run={runDirectory}");
            }
            var output = new FileInfo(outputPath);
            if (output.LastWriteTimeUtc < runStartedUtc.AddSeconds(-1) ||
                output.Length is <= 0 or > MaximumRawOutputBytes)
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_output_invalid",
                    "The capture Viewer bridge output is stale or outside its byte bound.",
                    $"bytes={output.Length}; run={runDirectory}");
            }

            JsonDocument document;
            try
            {
                await using var stream = new FileStream(
                    outputPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                    1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                document = await JsonDocument.ParseAsync(
                    stream, new JsonDocumentOptions { MaxDepth = 128 });
            }
            catch (Exception exception) when (
                exception is JsonException or IOException or UnauthorizedAccessException)
            {
                return Fail(ErrorCategory.Viewer, "capture.viewer_output_invalid",
                    "The capture Viewer bridge output is not valid bounded JSON.",
                    exception.GetType().Name);
            }

            var validation = ValidateDocument(
                document.RootElement, artifact, requestId, mode, target);
            validation ??= mode == CaptureViewerProbeMode.LiveTargetExport
                ? ValidateLiveTargetExport(
                    document.RootElement, liveExportPath!, runStartedUtc)
                : null;
            validation ??= mode == CaptureViewerProbeMode.LiveTargetPixel
                ? ValidateLiveTargetPixel(document.RootElement)
                : null;
            if (validation is not null)
            {
                document.Dispose();
                return new(null, validation);
            }
            stopwatch.Stop();
            return new(new(
                document, outputPath, stopwatch.Elapsed, ModeName(mode), target), null);
        }
        finally
        {
            process?.Dispose();
            if (viewerPid >= 0)
            {
                await CleanupRelatedHelpersAsync(
                    viewerDirectory, viewerPid, baselineProcesses);
            }
            DeleteExactInputCopy(inputPath, runDirectory, artifact.ByteLength);
        }
    }

    public static FactProvenance CreateProvenance(
        CaptureViewerProbeRun run,
        CaptureArtifact artifact,
        string projection)
    {
        var root = run.Document.RootElement;
        return new(
            run.Mode switch
            {
                "capture-live-target-export" =>
                    "nsightViewerGraphicsCaptureLiveReplayBuiltInExport",
                "capture-live-target-pixel" =>
                    "nsightViewerGraphicsCaptureLiveReplayDecodedModels",
                _ => "nsightViewerGraphicsCaptureOfflineDecodedQtModels",
            },
            SupportLevel,
            run.Target.ProductVersion,
            run.Target.ProductBuild,
            run.Target.ProductSku,
            RequiredString(root, "qtRuntimeVersion"),
            RequiredString(root, "pluginVersion"),
            artifact.ArtifactIdentity,
            RequiredString(root, "schema"),
            projection,
            run.Mode);
    }

    private static async Task<string> PrepareInputCopyAsync(
        CaptureArtifact artifact,
        string runDirectory,
        int timeoutMs)
    {
        if (timeoutMs <= 0) throw new OperationCanceledException();
        var inputDirectory = Path.Combine(runDirectory, "input");
        Directory.CreateDirectory(inputDirectory);
        var destination = Path.Combine(inputDirectory, artifact.FileName);
        using var cancellation = new CancellationTokenSource(timeoutMs);
        await using (var source = new FileStream(
            artifact.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
        await using (var copy = new FileStream(
            destination, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            await source.CopyToAsync(copy, 1024 * 1024, cancellation.Token);
            await copy.FlushAsync(cancellation.Token);
        }
        File.SetLastWriteTimeUtc(destination, artifact.LastWriteTimeUtc);
        if (new FileInfo(destination).Length != artifact.ByteLength ||
            !CaptureArtifactReader.MatchesSnapshot(artifact))
        {
            throw new IOException("The capture snapshot changed while the isolated copy was made.");
        }
        return destination;
    }

    private static void DeleteExactInputCopy(
        string inputPath,
        string runDirectory,
        long expectedLength)
    {
        try
        {
            var resolvedInput = Path.GetFullPath(inputPath);
            var resolvedRoot = Path.GetFullPath(runDirectory)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (resolvedInput.StartsWith(resolvedRoot, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(resolvedInput) &&
                new FileInfo(resolvedInput).Length == expectedLength)
            {
                File.Delete(resolvedInput);
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private static OperationError? ValidateDocument(
        JsonElement root,
        CaptureArtifact artifact,
        string requestId,
        CaptureViewerProbeMode mode,
        CaptureViewerTarget target)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !TryString(root, "requestId", out var observedRequest) ||
            observedRequest != requestId)
        {
            return Error(ErrorCategory.Viewer, "capture.viewer_request_identity_mismatch",
                "The capture Viewer response does not match this request.");
        }
        if (!TryString(root, "reportId", out var reportId) || reportId != artifact.ReportId)
        {
            return Error(ErrorCategory.Viewer, "capture.viewer_artifact_identity_mismatch",
                "The capture Viewer response does not match the requested artifact.");
        }
        var expectedSchema = SchemaName(mode);
        if (!TryString(root, "schema", out var schema) || schema != expectedSchema)
        {
            return Error(ErrorCategory.AdapterMismatch, "capture.viewer_schema_mismatch",
                "The capture Viewer bridge schema changed.",
                $"expected={expectedSchema}; observed={schema ?? "missing"}");
        }
        if (!TryString(root, "mode", out var observedMode) || observedMode != ModeName(mode) ||
            !TryString(root, "applicationVersion", out var applicationVersion) ||
            applicationVersion != target.ApplicationVersion ||
            !TryString(root, "qtRuntimeVersion", out var qtRuntime) ||
            qtRuntime != target.QtRuntimeVersion ||
            !TryString(root, "qtCompileVersion", out var qtCompile) ||
            qtCompile != target.QtCompileVersion ||
            !TryString(root, "pluginVersion", out var bridge) ||
            bridge != ViewerProbeRunner.ExpectedBridgeVersion)
        {
            return Error(ErrorCategory.AdapterMismatch, "capture.viewer_runtime_mismatch",
                "The capture Viewer runtime/Qt/bridge does not match the exact admitted entry.");
        }
        if (!root.TryGetProperty("verifiedHostTarget", out var verified) ||
            verified.ValueKind != JsonValueKind.Object ||
            !TryString(verified, "nsightVersion", out var nsightVersion) ||
            nsightVersion != target.NsightVersion ||
            !TryString(verified, "nsightBuild", out var nsightBuild) ||
            nsightBuild != target.ProductBuild ||
            !TryString(verified, "compatibilityProfile", out var profile) ||
            profile != target.CompatibilityProfile)
        {
            return Error(ErrorCategory.AdapterMismatch, "capture.viewer_host_unverified",
                "The capture bridge did not verify the exact replay host entry.");
        }
        if (!TryString(root, "status", out var status))
        {
            return Error(ErrorCategory.Viewer, "capture.viewer_status_missing",
                "The capture Viewer response has no completion status.");
        }
        if (status == "error")
        {
            var stage = TryString(root, "stage", out var observedStage)
                ? observedStage : "unknown";
            return stage switch
            {
                "event-target-not-found" => Error(ErrorCategory.NotFound,
                    "capture.event_not_found",
                    "The exact capture event selector was not found."),
                "capture-event-parameters-limit-exceeded" => Error(
                    ErrorCategory.Unavailable,
                    "capture.event_parameters_too_large",
                    "The selected event's parameter tree exceeds the admitted 1,000-node bound."),
                "capture-debugger-live-current-target-not-found" => Error(
                    ErrorCategory.NotFound,
                    "capture.current_target_not_found",
                    "The requested target ordinal is not available at the exact selected event."),
                "capture-live-target-pixel-out-of-range" => Error(
                    ErrorCategory.InvalidInput,
                    "capture.pixel_out_of_range",
                    "The requested pixel coordinate is outside the selected target."),
                "capture-live-target-export-action-mismatch" => Error(
                    ErrorCategory.Unavailable,
                    "capture.target_export_unavailable",
                    "The exact Resource Viewer built-in PNG export is unavailable."),
                "capture-live-target-pixel-surface-mismatch" => Error(
                    ErrorCategory.AdapterMismatch,
                    "capture.live_pixel_projection_mismatch",
                    "The exact Resource Viewer pixel surface changed."),
                _ => Error(ErrorCategory.Viewer, "capture.viewer_bridge_error",
                    "The capture Viewer bridge returned a structured error.",
                    $"stage={stage}"),
            };
        }
        if (status != "complete")
        {
            return Error(ErrorCategory.Viewer, "capture.viewer_output_incomplete",
                "The capture Viewer bridge did not reach complete status.",
                $"status={status}");
        }
        return null;
    }

    private static OperationError? ValidateLiveTargetExport(
        JsonElement root,
        string expectedPath,
        DateTime runStartedUtc)
    {
        if (!TryString(root, "exportPath", out var observedPath) ||
            !string.Equals(
                Path.GetFullPath(observedPath!),
                Path.GetFullPath(expectedPath),
                StringComparison.OrdinalIgnoreCase) ||
            !root.TryGetProperty("exportComplete", out var complete) ||
            complete.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("liveReplayStopped", out var stopped) ||
            stopped.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("finalSelectionMatchesTarget", out var selection) ||
            selection.ValueKind != JsonValueKind.True)
        {
            return Error(ErrorCategory.Viewer, "capture.live_export_incomplete",
                "The built-in current-target export did not close its exact Live Replay lifecycle.");
        }
        if (!File.Exists(expectedPath))
        {
            return Error(ErrorCategory.Viewer, "capture.live_export_missing",
                "The Viewer reported a current-target export but its isolated artifact is missing.");
        }
        var file = new FileInfo(expectedPath);
        if (file.Length is <= 0 or > MaximumLiveExportBytes ||
            file.LastWriteTimeUtc < runStartedUtc.AddSeconds(-1) ||
            !root.TryGetProperty("exportByteLength", out var reportedLength) ||
            !reportedLength.TryGetInt64(out var length) || length != file.Length)
        {
            return Error(ErrorCategory.Viewer, "capture.live_export_invalid",
                "The current-target export is stale, incomplete, or outside its byte bound.",
                $"bytes={file.Length}");
        }
        try
        {
            Span<byte> signature = stackalloc byte[8];
            using var stream = new FileStream(
                expectedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Read(signature) != signature.Length ||
                !signature.SequenceEqual(new byte[]
                    { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            {
                return Error(ErrorCategory.Viewer, "capture.live_export_invalid_png",
                    "The Viewer current-target artifact is not a valid PNG export.");
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return Error(ErrorCategory.Viewer, "capture.live_export_unreadable",
                "The Viewer current-target artifact could not be validated.",
                exception.GetType().Name);
        }
        return null;
    }

    private static OperationError? ValidateLiveTargetPixel(JsonElement root)
    {
        if (!root.TryGetProperty("pixelComplete", out var complete) ||
            complete.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("liveReplayStopped", out var stopped) ||
            stopped.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("finalSelectionMatchesTarget", out var selection) ||
            selection.ValueKind != JsonValueKind.True ||
            !root.TryGetProperty("pixel", out var pixel) ||
            pixel.ValueKind != JsonValueKind.Object)
        {
            return Error(ErrorCategory.Viewer, "capture.live_pixel_incomplete",
                "The current-target pixel read did not close its exact Live Replay lifecycle.");
        }
        return null;
    }

    private static HashSet<int> SnapshotProcessIds() =>
        ViewerProcessRelationships.SnapshotParentProcessIds().Keys.ToHashSet();

    private static async Task<IReadOnlyList<OwnedViewerChild>> CleanupRelatedHelpersAsync(
        string viewerDirectory,
        int viewerPid,
        IReadOnlySet<int> baseline)
    {
        var relationships = ViewerProcessRelationships.SnapshotParentProcessIds()
            .Where(item => !baseline.Contains(item.Key))
            .ToDictionary(item => item.Key, item => item.Value);
        var relatedIds = new HashSet<int>();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var relationship in relationships)
            {
                if (!relatedIds.Contains(relationship.Key) &&
                    (relationship.Value == viewerPid || relatedIds.Contains(relationship.Value)))
                {
                    relatedIds.Add(relationship.Key);
                    changed = true;
                }
            }
        }

        var owned = new List<OwnedViewerChild>();
        foreach (var processId in relatedIds)
        {
            if (TryOwnedViewerChild(
                    processId,
                    relationships.GetValueOrDefault(processId, -1),
                    viewerDirectory,
                    out var child))
            {
                owned.Add(child!);
            }
        }
        var ordered = owned.OrderByDescending(child =>
        {
            var depth = 0;
            var parent = child.ParentId;
            while (parent != viewerPid && depth < 16 &&
                relationships.TryGetValue(parent, out var nextParent))
            {
                ++depth;
                parent = nextParent;
            }
            return depth;
        }).ToArray();
        foreach (var helper in ordered)
        {
            try
            {
                using var process = Process.GetProcessById(helper.Id);
                process.Kill(true);
                await process.WaitForExitAsync();
            }
            catch (Exception exception) when (
                exception is ArgumentException or InvalidOperationException or
                    Win32Exception or NotSupportedException)
            {
            }
        }
        return ordered;
    }

    private static bool TryOwnedViewerChild(
        int processId,
        int parentId,
        string viewerDirectory,
        out OwnedViewerChild? child)
    {
        child = null;
        try
        {
            using var process = Process.GetProcessById(processId);
            var path = Path.GetFullPath(process.MainModule?.FileName ?? string.Empty);
            var directory = Path.GetDirectoryName(path);
            if (!string.Equals(
                    Path.GetFullPath(directory ?? string.Empty),
                    Path.GetFullPath(viewerDirectory),
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            child = new(
                processId,
                parentId,
                Path.GetFileName(path).Equals(
                    "CrashReporter.exe", StringComparison.OrdinalIgnoreCase));
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or Win32Exception or
                InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    private static async Task<bool> WaitForExitAsync(Process process, int timeoutMs)
    {
        if (timeoutMs <= 0) return false;
        using var cancellation = new CancellationTokenSource(timeoutMs);
        try
        {
            await process.WaitForExitAsync(cancellation.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(true);
                process.WaitForExit(5_000);
            }
        }
        catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
        }
    }

    private static int Remaining(int timeoutMs, Stopwatch stopwatch) =>
        Math.Max(0, timeoutMs - checked((int)Math.Min(
            int.MaxValue, stopwatch.ElapsedMilliseconds)));

    private static string ModeName(CaptureViewerProbeMode mode) => mode switch
    {
        CaptureViewerProbeMode.EventOutline => "capture-event-outline",
        CaptureViewerProbeMode.EventParameters => "capture-event-parameters",
        CaptureViewerProbeMode.EventFacts => "capture-event-facts",
        CaptureViewerProbeMode.ObjectDetails => "capture-object-details",
        CaptureViewerProbeMode.LiveTargetExport => "capture-live-target-export",
        CaptureViewerProbeMode.LiveTargetPixel => "capture-live-target-pixel",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    private static string SchemaName(CaptureViewerProbeMode mode) => mode switch
    {
        CaptureViewerProbeMode.EventOutline => "NsightSolidProbeCaptureEventOutlineV1",
        CaptureViewerProbeMode.EventParameters => "NsightSolidProbeCaptureEventParametersV1",
        CaptureViewerProbeMode.EventFacts => "NsightSolidProbeCaptureEventFactsV1",
        CaptureViewerProbeMode.ObjectDetails => "NsightSolidProbeCaptureObjectDetailsV1",
        CaptureViewerProbeMode.LiveTargetExport => "NsightSolidProbeCaptureLiveTargetExportV1",
        CaptureViewerProbeMode.LiveTargetPixel => "NsightSolidProbeCaptureLiveTargetPixelV1",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    private static bool TryString(JsonElement root, string name, out string? value)
    {
        if (root.TryGetProperty(name, out var element) &&
            element.ValueKind == JsonValueKind.String)
        {
            value = element.GetString();
            return true;
        }
        value = null;
        return false;
    }

    private static string RequiredString(JsonElement root, string name) =>
        root.GetProperty(name).GetString()!;

    private static CaptureViewerProbeRunResult Fail(
        ErrorCategory category,
        string code,
        string message,
        string? detail = null) =>
        new(null, Error(category, code, message, detail));

    private static OperationError Error(
        ErrorCategory category,
        string code,
        string message,
        string? detail = null) =>
        new(category, code, message, detail);

    private sealed record OwnedViewerChild(
        int Id,
        int ParentId,
        bool IsCrashReporter);
}
