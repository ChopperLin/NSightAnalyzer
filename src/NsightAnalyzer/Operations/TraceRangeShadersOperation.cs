using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceRangeShadersOperation
{
    public static Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        string? shaderHash,
        int? shaderOccurrence,
        int cursor,
        int limit,
        bool sampledOnly = false,
        string sort = "preorder",
        string? stageContains = null) =>
        ViewerRangeShadersReader.ReadAsync(
            tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath,
            shaderHash, shaderOccurrence, cursor, limit,
            sampledOnly, sort, stageContains);
}
