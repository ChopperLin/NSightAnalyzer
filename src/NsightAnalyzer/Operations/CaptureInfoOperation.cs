using NsightAnalyzer.Adapters.NsightCapture2026_2;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;
using System.Diagnostics;

namespace NsightAnalyzer.Operations;

internal static class CaptureInfoOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string capturePath,
        string? replayerPath,
        int timeoutMs,
        string identityMode)
    {
        var stopwatch = Stopwatch.StartNew();
        var opened = await CaptureArtifactReader.OpenAsync(
            capturePath, identityMode, timeoutMs);
        if (!opened.IsSuccess) return OperationResult.Failure(opened.Error!);
        var artifact = opened.Artifact!;

        var remaining = Remaining(timeoutMs, stopwatch);
        if (remaining <= 0) return Timeout(timeoutMs);

        var decoded = await CaptureReplayMetadataRunner.RunAsync(
            artifact, CaptureReplayMetadataMode.Info, replayerPath, remaining);
        if (!decoded.IsSuccess) return OperationResult.Failure(decoded.Error!);

        using var run = decoded.Run!;
        try
        {
            var value = CaptureMetadataProjection.ProjectInfo(
                run.Document.RootElement, artifact, run);
            return OperationResult.Success(value,
                [CaptureReplayMetadataRunner.CreateProvenance(
                    run, artifact, "capture.info/v1")],
                CaptureReplayMetadataRunner.Warnings(run));
        }
        catch (CaptureMetadataSchemaException exception)
        {
            return ProjectionFailure(exception);
        }
    }

    internal static OperationResult ProjectionFailure(
        CaptureMetadataSchemaException exception) =>
        OperationResult.Failure(ErrorCategory.AdapterMismatch,
            "capture.metadata_schema_mismatch",
            "The decoded Graphics Capture metadata does not match the pinned projection.",
            exception.Message);

    internal static int Remaining(int timeoutMs, Stopwatch stopwatch) =>
        Math.Max(0, timeoutMs - checked((int)Math.Min(int.MaxValue, stopwatch.ElapsedMilliseconds)));

    internal static OperationResult Timeout(int timeoutMs) =>
        OperationResult.Failure(ErrorCategory.Timeout, "capture.metadata_timeout",
            "The Graphics Capture operation exceeded its overall timeout.",
            $"timeoutMs={timeoutMs}");
}
