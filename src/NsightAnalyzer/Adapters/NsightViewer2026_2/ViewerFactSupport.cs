using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerFactSupport
{
    public static IReadOnlyList<OperationWarning> ViewerWarnings =>
    [
        new(
            "viewer.unsupported_version_pinned",
            "Facts were decoded through an unsupported, version-pinned Nsight Viewer model adapter."),
    ];

    public static IReadOnlyList<OperationWarning> ShaderWarnings =>
    [
        .. ViewerWarnings,
        new("trace.shader_sample_scope_unverified",
            "The event scope identifies the verified Viewer selection, not proof that PC samples are filtered to that range. Some reports retain report-wide attribution; do not infer pass-local execution counts or timing from these samples alone."),
    ];

    public static OperationWarning PendingDependencySamplesWarning { get; } = new(
        "trace.shader_dependency_samples_pending",
        "Dependency-attributed samples were still pending ('...') in the Viewer for one or more shaders; sampleCount and stall facts remain valid.");

    public static OperationResult ScopeUnsupportedFailure(
        BridgeScopeUnsupportedException exception) =>
        OperationResult.Failure(
            ErrorCategory.Unsupported,
            exception.Code,
            exception.Message,
            exception.Detail);

    public static OperationResult ProjectionFailure(Exception exception) =>
        OperationResult.Failure(
            ErrorCategory.AdapterMismatch,
            "viewer.projection_mismatch",
            "The decoded Viewer model does not match the pinned semantic projection.",
            exception.Message.Length <= 512
                ? exception.Message
                : exception.Message[..512]);
}
