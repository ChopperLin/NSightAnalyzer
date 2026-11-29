using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceEventsOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int cursor,
        int limit,
        int? withinEventOrdinal = null,
        string? nameContains = null,
        bool actionOnly = false,
        int? aroundEventOrdinal = null,
        int before = 5,
        int after = 15) =>
        ViewerEventsReader.ReadAsync(
            tracePath,
            viewerPath,
            timeoutMs,
            cursor,
            limit,
            withinEventOrdinal,
            nameContains,
            actionOnly,
            aroundEventOrdinal,
            before,
            after);
}
