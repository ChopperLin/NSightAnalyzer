using System.Diagnostics;
using System.Globalization;
using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class CaptureEventOutlineOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? viewerPath,
        int timeoutMs,
        int cursor,
        int limit)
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

        var probe = await CaptureViewerProbeRunner.RunWithRecoveryAsync(
            preflight.Artifact,
            CaptureViewerProbeMode.EventOutline,
            new Dictionary<string, string>
            {
                ["EVENT_OFFSET"] = cursor.ToString(CultureInfo.InvariantCulture),
                ["EVENT_LIMIT"] = limit.ToString(CultureInfo.InvariantCulture),
            },
            preflight.ViewerPath,
            remaining);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }

        using var run = probe.Run!;
        try
        {
            var value = CaptureViewerProjection.ProjectOutline(
                run.Document.RootElement, cursor, limit);
            return OperationResult.Success(
                value,
                [
                    CaptureReplayMetadataRunner.CreateProvenance(
                        preflight.Metadata, preflight.Artifact,
                        "capture.offline-preflight/v1"),
                    CaptureViewerProbeRunner.CreateProvenance(
                        run, preflight.Artifact, "capture.event-outline/v1"),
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
            return ProjectionFailure(exception);
        }
    }

    internal static OperationResult ProjectionFailure(
        CaptureViewerSchemaException exception) =>
        OperationResult.Failure(
            ErrorCategory.AdapterMismatch,
            "capture.viewer_projection_mismatch",
            "The decoded capture Viewer model does not match the pinned semantic projection.",
            exception.Message.Length <= 512
                ? exception.Message
                : exception.Message[..512]);
}
