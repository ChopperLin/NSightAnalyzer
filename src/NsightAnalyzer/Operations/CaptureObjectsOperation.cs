using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;
using System.Diagnostics;

namespace NsightAnalyzer.Operations;

internal static class CaptureObjectsOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? replayerPath,
        int timeoutMs,
        int cursor,
        int limit,
        IReadOnlyList<string> exactTypes,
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
            artifact, CaptureReplayMetadataMode.Objects, replayerPath, remaining);
        if (!decoded.IsSuccess) return OperationResult.Failure(decoded.Error!);

        using var run = decoded.Run!;
        try
        {
            var value = CaptureMetadataProjection.ProjectObjects(
                run.Document.RootElement, cursor, limit, exactTypes, nameContains);
            return OperationResult.Success(value,
                [CaptureReplayMetadataRunner.CreateProvenance(
                    run, artifact, "capture.objects/v1")],
                CaptureReplayMetadataRunner.Warnings(run));
        }
        catch (CaptureMetadataSchemaException exception)
        {
            return CaptureInfoOperation.ProjectionFailure(exception);
        }
    }
}
