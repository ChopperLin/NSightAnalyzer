using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal sealed class CaptureOfflineReplayPreflight : IDisposable
{
    public CaptureOfflineReplayPreflight(
        CaptureArtifact artifact,
        CaptureReplayRun metadata,
        string viewerPath)
    {
        Artifact = artifact;
        Metadata = metadata;
        ViewerPath = viewerPath;
    }

    public CaptureArtifact Artifact { get; }
    public CaptureReplayRun Metadata { get; }
    public string ViewerPath { get; }

    public void Dispose() => Metadata.Dispose();
}

internal sealed record CaptureOfflineReplayPreflightResult(
    CaptureOfflineReplayPreflight? Preflight,
    OperationError? Error)
{
    public bool IsSuccess => Preflight is not null;
}

internal static class CaptureOfflineReplayPreflightRunner
{
    public static async Task<CaptureOfflineReplayPreflightResult> RunAsync(
        string capturePath,
        string? viewerPathOverride,
        int timeoutMs)
    {
        var opened = await CaptureArtifactReader.OpenAsync(
            capturePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return new(null, opened.Error);
        }
        var artifact = opened.Artifact!;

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
        var metadata = await CaptureReplayMetadataRunner.RunAsync(
            artifact,
            CaptureReplayMetadataMode.Info,
            CaptureViewerTargets.ReplayerBeside(viewerPath),
            timeoutMs);
        if (!metadata.IsSuccess)
        {
            return new(null, metadata.Error);
        }

        try
        {
            if (CaptureMetadataProjection.ProjectHasUnsupportedOperations(
                    metadata.Run!.Document.RootElement))
            {
                metadata.Run.Dispose();
                return Fail(ErrorCategory.Unavailable, "capture.unsupported_operations",
                    "The capture declares unsupported operations, so Offline Replay completeness cannot be guaranteed.");
            }
            return new(new(artifact, metadata.Run, viewerPath), null);
        }
        catch (CaptureMetadataSchemaException exception)
        {
            metadata.Run!.Dispose();
            return Fail(ErrorCategory.AdapterMismatch, "capture.metadata_schema_mismatch",
                "The Graphics Capture completeness metadata does not match schema 1.",
                exception.Message);
        }
    }

    private static CaptureOfflineReplayPreflightResult Fail(
        ErrorCategory category,
        string code,
        string message,
        string? detail = null) =>
        new(null, new(category, code, message, detail));
}
