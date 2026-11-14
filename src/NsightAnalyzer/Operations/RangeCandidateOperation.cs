using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class RangeCandidateOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        string? nameContains,
        string grain,
        int? withinEventOrdinal,
        int cursor,
        int limit) =>
        ViewerRangeCandidateReader.ReadAsync(tracePath, viewerPath, timeoutMs, nameContains, grain, withinEventOrdinal, cursor, limit);
}
