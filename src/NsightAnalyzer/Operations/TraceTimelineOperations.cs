using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceTimelineMetricsOperation
{
    public static Task<OperationResult> ExecuteAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ViewerTimelineReader.ReadMetricsAsync(trace, viewer, timeout, cursor, limit);
}
internal static class TraceTimelineSamplesOperation
{
    public static Task<OperationResult> ExecuteAsync(string trace, string? viewer, int timeout, string key, int cursor, int limit) =>
        ViewerTimelineReader.ReadSamplesAsync(trace, viewer, timeout, key, cursor, limit);
}
internal static class TraceContextIntervalsOperation
{
    public static Task<OperationResult> ExecuteAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ViewerTimelineReader.ReadContextsAsync(trace, viewer, timeout, cursor, limit);
}
internal static class TraceQueueSyncEventsOperation
{
    public static Task<OperationResult> ExecuteAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ViewerTimelineReader.ReadSynchronizationAsync(trace, viewer, timeout, cursor, limit);
}
