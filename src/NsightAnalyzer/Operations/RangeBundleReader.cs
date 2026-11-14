using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class RangeBundleReader
{
    public static Task<OperationResult> ReadAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int eventOrdinal,
        IReadOnlyList<string> metricTables,
        RangeSections sections) =>
        ViewerRangeBundleReader.ReadAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, metricTables, sections);
}
