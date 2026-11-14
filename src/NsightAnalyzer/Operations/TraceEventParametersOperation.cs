using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceEventParametersOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath) =>
        ViewerEventParametersReader.ReadAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath);
}
