using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceRangeMetricCatalogOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        int cursor,
        int limit) =>
        ViewerMetricCatalogReader.ReadAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath, cursor, limit);
}
