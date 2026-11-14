using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

internal static class TraceShaderSourceOperation
{
    // Internal composition keeps one bounded Viewer read for filtering and ordering.
    // The public atom retains its original source-order cursor/limit contract.
    internal static Task<OperationResult> ReadCompleteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        string shaderStage,
        string shaderHash,
        int shaderOccurrence) =>
        ExecuteAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath,
            shaderStage, shaderHash, shaderOccurrence, 0, int.MaxValue);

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
        ViewerShaderSourceReader.ReadAsync(tracePath, viewerPath, timeoutMs, eventOrdinal, eventPath, shaderStage, shaderHash, shaderOccurrence, cursor, limit);
}
