using System.Diagnostics;
using System.Globalization;
using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class CaptureLiveTargetExportOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        int targetOrdinal)
    {
        var stopwatch = Stopwatch.StartNew();
        var preflightResult = await CaptureOfflineReplayPreflightRunner.RunAsync(
            capturePath, viewerPath, timeoutMs);
        if (!preflightResult.IsSuccess)
        {
            return OperationResult.Failure(preflightResult.Error!);
        }
        using var preflight = preflightResult.Preflight!;
        var remaining = CaptureInfoOperation.Remaining(timeoutMs, stopwatch);
        if (remaining <= 0) return CaptureInfoOperation.Timeout(timeoutMs);

        var settings = new Dictionary<string, string>
        {
            ["CAPTURE_LIVE_CURRENT_TARGET_ROW"] =
                targetOrdinal.ToString(CultureInfo.InvariantCulture),
        };
        if (eventOrdinal is not null)
        {
            settings["EVENT_ORDINAL"] =
                eventOrdinal.Value.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            settings["EVENT_PATH"] = eventPath!.Replace('.', '/');
        }
        var probe = await CaptureViewerProbeRunner.RunWithRecoveryAsync(
            preflight.Artifact,
            CaptureViewerProbeMode.LiveTargetExport,
            settings,
            preflight.ViewerPath,
            remaining);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }

        using var run = probe.Run!;
        try
        {
            var value = CaptureViewerProjection.ProjectLiveTargetExport(
                run.Document.RootElement,
                eventOrdinal,
                eventPath,
                targetOrdinal);
            return OperationResult.Success(
                value,
                [
                    CaptureReplayMetadataRunner.CreateProvenance(
                        preflight.Metadata, preflight.Artifact,
                        "capture.live-preflight/v1"),
                    CaptureViewerProbeRunner.CreateProvenance(
                        run, preflight.Artifact,
                        "capture.export-current-target/v1"),
                ],
                [
                    .. CaptureReplayMetadataRunner.Warnings(preflight.Metadata),
                    .. ViewerFactSupport.ViewerWarnings,
                    new OperationWarning(
                        "capture.live_replay_environment_dependent",
                        "The image was decoded by GPU-dependent Live Replay on the current device/driver; it is not original-application timing or proof of cross-device equivalence."),
                    new OperationWarning(
                        "capture.export_artifact_retained",
                        "The Viewer-created PNG is retained at the returned isolated local path."),
                    .. probe.Recovered
                        ? [new OperationWarning(
                            "capture.viewer_recovered",
                            "The first Live Replay Viewer attempt crashed or stalled; one isolated retry completed successfully.")]
                        : Array.Empty<OperationWarning>(),
                ]);
        }
        catch (CaptureViewerSchemaException exception)
        {
            return CaptureEventOutlineOperation.ProjectionFailure(exception);
        }
    }
}
