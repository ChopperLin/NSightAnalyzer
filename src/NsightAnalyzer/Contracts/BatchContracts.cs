namespace NsightAnalyzer.Contracts;

public sealed record BatchCommandResult(
    string Id,
    string Operation,
    bool IsSuccess,
    object? Value = null,
    OperationError? Error = null,
    IReadOnlyList<OperationWarning>? Warnings = null);

public sealed record BatchValue(
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    bool StoppedEarly,
    string SessionDisposition,
    IReadOnlyList<BatchCommandResult> Results);
