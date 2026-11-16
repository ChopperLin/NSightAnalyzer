using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;
using System.Diagnostics;

namespace NsightAnalyzer.Operations;

internal static class CaptureEventsOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? replayerPath,
        int timeoutMs,
        int cursor,
        int limit,
        string? nameContains)
    {
        var stopwatch = Stopwatch.StartNew();
        var opened = await CaptureArtifactReader.OpenAsync(
            capturePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess) return OperationResult.Failure(opened.Error!);
        var artifact = opened.Artifact!;

        var remaining = CaptureInfoOperation.Remaining(timeoutMs, stopwatch);
        if (remaining <= 0) return CaptureInfoOperation.Timeout(timeoutMs);

        var decoded = await CaptureReplayMetadataRunner.RunAsync(
            artifact, CaptureReplayMetadataMode.Functions, replayerPath, remaining);
        if (!decoded.IsSuccess) return OperationResult.Failure(decoded.Error!);

        using var run = decoded.Run!;
        try
        {
            var value = CaptureMetadataProjection.ProjectEvents(
                run.Document.RootElement, cursor, limit, nameContains);
            return OperationResult.Success(value,
                [CaptureReplayMetadataRunner.CreateProvenance(
                    run, artifact, "capture.events/v1")],
                CaptureReplayMetadataRunner.Warnings(run));
        }
        catch (CaptureMetadataSchemaException exception)
        {
            return CaptureInfoOperation.ProjectionFailure(exception);
        }
    }
}
