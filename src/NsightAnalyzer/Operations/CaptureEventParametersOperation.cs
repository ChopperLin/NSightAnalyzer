using System.Diagnostics;
using System.Globalization;
using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class CaptureEventParametersOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath)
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

        var settings = new Dictionary<string, string>();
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
            CaptureViewerProbeMode.EventParameters,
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
            var value = CaptureViewerProjection.ProjectParameters(
                run.Document.RootElement, eventOrdinal, eventPath);
            return OperationResult.Success(
                value,
                [
                    CaptureReplayMetadataRunner.CreateProvenance(
                        preflight.Metadata, preflight.Artifact,
                        "capture.offline-preflight/v1"),
                    CaptureViewerProbeRunner.CreateProvenance(
                        run, preflight.Artifact, "capture.event-parameters/v1"),
                ],
                [
                    .. CaptureReplayMetadataRunner.Warnings(preflight.Metadata),
                    .. ViewerFactSupport.ViewerWarnings,
                    .. probe.Recovered
                        ? [new OperationWarning(
                            "capture.viewer_recovered",
                            "The first Offline Replay Viewer attempt crashed or stalled; one isolated retry completed successfully.")]
                        : Array.Empty<OperationWarning>(),
                ]);
        }
        catch (CaptureViewerSchemaException exception)
        {
            return CaptureEventOutlineOperation.ProjectionFailure(exception);
        }
    }
}
