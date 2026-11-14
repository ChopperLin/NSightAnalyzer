using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceRtLiveStateOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        string shaderStage,
        string shaderHash,
        int shaderOccurrence,
        int cursor,
        int limit) =>
        ViewerRtLiveStateReader.ReadAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath, shaderStage, shaderHash, shaderOccurrence, cursor, limit);
}
