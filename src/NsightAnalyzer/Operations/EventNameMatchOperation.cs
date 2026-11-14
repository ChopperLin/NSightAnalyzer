using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class EventNameMatchOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        string name,
        bool contains,
        int cursor,
        int limit) =>
        ViewerEventNameMatchReader.ReadAsync(tracePath, viewerPath, timeoutMs, name, contains, cursor, limit);
}
