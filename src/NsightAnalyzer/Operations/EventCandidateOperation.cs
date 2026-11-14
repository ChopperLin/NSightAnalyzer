using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class EventCandidateOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        string nameContains,
        int? withinEventOrdinal,
        int cursor,
        int limit) =>
        ViewerEventCandidateReader.ReadAsync(tracePath, viewerPath, timeoutMs, nameContains, withinEventOrdinal, cursor, limit);
}
