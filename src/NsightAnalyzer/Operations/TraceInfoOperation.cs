using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceInfoOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        string identityMode) =>
        ViewerTraceInfoReader.ReadAsync(tracePath, viewerPath, timeoutMs, identityMode);
}
