using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceOutlineOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int cursor,
        int limit,
        string grain) =>
        ViewerOutlineReader.ReadAsync(tracePath, viewerPath, timeoutMs, cursor, limit, grain);
}
