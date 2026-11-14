using NsightAnalyzer.Core;
using System.Diagnostics;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal sealed record ViewerSessionOpenValue(
    bool HadSession,
    bool Ready,
    long ElapsedMilliseconds,
    int? IdleTimeoutMs,
    string WindowMode);

/// <summary>
/// Transport-only prewarm: starts (or reuses) the owned Viewer session for one
/// exact trace snapshot and returns once the report's Event List has loaded, so
/// later atoms skip the Viewer start and report load. It returns no trace facts.
/// </summary>
internal static class ViewerSessionOpenOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPathOverride,
        int timeoutMs)
    {
        var elapsed = Stopwatch.StartNew();
        var opened = await TraceArtifactReader.OpenAsync(tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        string viewerPath;
        try
        {
            viewerPath = ViewerHostTargets.ResolveViewerPath(viewerPathOverride);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return OperationResult.Failure(ErrorCategory.InvalidInput, "viewer.path_invalid",
                "The Nsight Viewer path is invalid.", exception.GetType().Name);
        }

        var hadSession = ViewerSessionTransport.HasLiveSession(opened.Artifact!, viewerPath);
        // One Event List row proves the report is decoded; the page is discarded.
        var probe = await ViewerProbeRunner.RunAsync(
            opened.Artifact!,
            ViewerProbeMode.EventExport,
            "NsightSolidProbeEventListV1",
            new Dictionary<string, string> { ["EVENT_OFFSET"] = "0", ["EVENT_LIMIT"] = "1" },
            viewerPathOverride,
            timeoutMs);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }
        using var run = probe.Run!;
        return OperationResult.Success(
            new ViewerSessionOpenValue(
                hadSession,
                true,
                elapsed.ElapsedMilliseconds,
                ViewerSessionTransport.LiveSessionIdleTimeoutMs(opened.Artifact!, viewerPath),
                ViewerSessionTransport.WindowMode),
            [ViewerProbeRunner.CreateProvenance(run, opened.Artifact!, "viewer-session.open/v1")]);
    }
}
