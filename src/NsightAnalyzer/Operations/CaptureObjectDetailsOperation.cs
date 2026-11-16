using System.Diagnostics;
using System.Globalization;
using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Operations;

internal static class CaptureObjectDetailsOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? viewerPathOverride,
        int timeoutMs,
        int sourceOrdinal,
        int cursor,
        int limit)
    {
        var stopwatch = Stopwatch.StartNew();
        var opened = await CaptureArtifactReader.OpenAsync(
            capturePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess) return OperationResult.Failure(opened.Error!);
        var artifact = opened.Artifact!;

        string viewerPath;
        try
        {
            viewerPath = CaptureViewerTargets.ResolveViewerPath(viewerPathOverride);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return OperationResult.Failure(
                ErrorCategory.InvalidInput,
                "capture.viewer_path_invalid",
                "The capture Viewer path is invalid.",
                exception.GetType().Name);
        }
        var remaining = CaptureInfoOperation.Remaining(timeoutMs, stopwatch);
        if (remaining <= 0) return CaptureInfoOperation.Timeout(timeoutMs);
        var decoded = await CaptureReplayMetadataRunner.RunAsync(
            artifact,
            CaptureReplayMetadataMode.Objects,
            CaptureViewerTargets.ReplayerBeside(viewerPath),
            remaining);
        if (!decoded.IsSuccess) return OperationResult.Failure(decoded.Error!);

        using var metadata = decoded.Run!;
        CaptureObjectFact objectKey;
        try
        {
            var resolved = CaptureMetadataProjection.ProjectObjects(
                metadata.Document.RootElement,
                sourceOrdinal,
                1,
                [],
                null);
            if (resolved.Objects.Items.Count != 1 ||
                resolved.Objects.Items[0].SourceOrdinal != sourceOrdinal)
            {
                return OperationResult.Failure(
                    ErrorCategory.NotFound,
                    "capture.object_not_found",
                    "The requested capture object source ordinal was not found.");
            }
            objectKey = resolved.Objects.Items[0];
        }
        catch (CaptureMetadataSchemaException exception)
        {
            return CaptureInfoOperation.ProjectionFailure(exception);
        }

        remaining = CaptureInfoOperation.Remaining(timeoutMs, stopwatch);
        if (remaining <= 0) return CaptureInfoOperation.Timeout(timeoutMs);
        var probe = await CaptureViewerProbeRunner.RunWithRecoveryAsync(
            artifact,
            CaptureViewerProbeMode.ObjectDetails,
            new Dictionary<string, string>
            {
                ["CAPTURE_OBJECT_SOURCE_ORDINAL"] =
                    objectKey.SourceOrdinal.ToString(CultureInfo.InvariantCulture),
                ["CAPTURE_OBJECT_UID"] =
                    objectKey.Uid.ToString(CultureInfo.InvariantCulture),
                ["CAPTURE_OBJECT_UID_OCCURRENCE"] =
                    objectKey.UidOccurrence.ToString(CultureInfo.InvariantCulture),
                ["CAPTURE_OBJECT_NAME"] = objectKey.ObjectName,
                ["CAPTURE_OBJECT_TYPE"] = objectKey.TypeName,
            },
            viewerPath,
            remaining);
        if (!probe.IsSuccess) return OperationResult.Failure(probe.Error!);

        using var run = probe.Run!;
        try
        {
            var value = CaptureViewerProjection.ProjectObjectDetails(
                run.Document.RootElement, objectKey, cursor, limit);
            return OperationResult.Success(
                value,
                [
                    CaptureReplayMetadataRunner.CreateProvenance(
                        metadata, artifact, "capture.object-key/v1"),
                    CaptureViewerProbeRunner.CreateProvenance(
                        run, artifact, "capture.object-details/v1"),
                ],
                [
                    .. CaptureReplayMetadataRunner.Warnings(metadata),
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
