using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Cli;

/// <summary>
/// Shared option definitions for the operation catalog. Options that mean the
/// same thing everywhere are declared once here, so `capabilities` cannot drift
/// from the parser.
/// </summary>
internal static class OperationParameters
{
    public const string ScopeGroup = "eventScope";

    public static OperationParameter TimelineMetricKey { get; } = new(
        "--metric-key", "string", true,
        "Exact trace-scoped key returned by trace.timeline-metrics; duplicate display labels keep distinct keys.");
    public static OperationParameter TimelineLimit => Limit with { Maximum = 10000 };

    public static OperationParameter Trace { get; } = new(
        "<trace>",
        "path",
        true,
        "Path to an existing .ngfx-gputrace report. Positional, first argument.");

    public static OperationParameter Capture { get; } = new(
        "<capture>",
        "path",
        true,
        "Path to an existing fixture-verified .ngfx-capture file. Positional, first argument.");

    public static OperationParameter Viewer { get; } = new(
        "--viewer",
        "path",
        false,
        "Exact ngfx-ui.exe of the pinned Viewer build.",
        Default: "an installed verified Viewer (2026.2 preferred, then 2026.3.1)");

    public static OperationParameter CaptureViewer { get; } = new(
        "--viewer",
        "path",
        false,
        "Exact ngfx-ui.exe of the fixture-verified Graphics Capture Offline Replay build.",
        Default: "Nsight Graphics 2026.2 ngfx-ui.exe");

    public static OperationParameter Replayer { get; } = new(
        "--replayer",
        "path",
        false,
        "Exact ngfx-replay.exe of the pinned Graphics Capture decoder build.",
        Default: "Nsight Graphics 2026.2 ngfx-replay.exe");

    public static OperationParameter ShaderPdbPath { get; } = new(
        "--shader-pdb-path", "path", false,
        "Directory holding separate shader debug information (PDB) files. Repeatable. Added once, checked, to the " +
        "Viewer's per-user Tools > Options > Search Paths > Separate Shader Debug Information list (it persists " +
        "and also applies to the GUI); a session started under other search paths is restarted.",
        Repeatable: true);

    public static OperationParameter ShaderSourcePath { get; } = new(
        "--shader-source-path", "path", false,
        "Directory holding HLSL source files. Repeatable. Added to the Viewer's per-user Search Paths > Shader " +
        "Source list in the same way; only needed when the PDB does not embed its sources.",
        Repeatable: true);

    public static OperationParameter SessionIdleTimeout { get; } = new(
        "--session-idle-timeout-ms", "integer", false,
        "How long the reusable Viewer session for this trace stays warm without requests, in milliseconds " +
        "(10000..3600000). Applies to a new session and updates a running one; transport only.",
        Default: "1800000 for a new session; a running session keeps its current value",
        Minimum: 10000,
        Maximum: 3600000);

    public static OperationParameter Workspace { get; } = new(
        "--workspace", "path", false,
        "Absolute task workspace. Anchors run artifacts and reusable Viewer sessions under its .local directory across working directories; use the same value when closing the session.",
        Default: "existing NSIGHT_ANALYZER_RUN_ROOT/SESSION_ROOT overrides, otherwise the current working directory");

    public static OperationParameter Compact { get; } = new(
        "--compact", "flag", false,
        "Legacy alias for the default concise JSON formatting; mutually exclusive with --pretty.");

    public static OperationParameter Pretty { get; } = new(
        "--pretty",
        "flag",
        false,
        "Indent JSON for human reading. Default output is already concise JSON.");

    public static OperationParameter Detail { get; } = new(
        "--detail", "flag", false,
        "Include metric descriptions, comparison table summaries, shader instruction vectors and complete stall distributions; paging still applies. For capabilities, include all parameter definitions.");

    public static OperationParameter Sections { get; } = new(
        "--sections", "string", false,
        "Comma-separated fact families. Only requested families are read; all requested families must succeed. Timing is always returned. Use timing alone to avoid metrics and shader loading.",
        Default: "metrics", AllowedValues: ["timing", "metrics", "shaders", "instruction-mix"]);

    public static OperationParameter InspectSections { get; } = Sections with
    {
        Default = "metrics,shaders",
    };

    public static OperationParameter TimeoutMs { get; } = new(
        "--timeout-ms",
        "integer",
        false,
        "Overall bound for the operation.",
        Default: "180000",
        Minimum: 1,
        Maximum: ContractLimits.MaximumTimeoutMs);

    public static OperationParameter Cursor { get; } = new(
        "--cursor",
        "integer",
        false,
        "Zero-based index of the first item to return. Use the previous page's " +
        "nextCursor to continue.",
        Default: "0",
        Minimum: 0);

    public static OperationParameter Limit { get; } = new(
        "--limit",
        "integer",
        false,
        "Maximum items to return in one page.",
        Default: "20",
        Minimum: 1,
        Maximum: ContractLimits.MaximumPageLimit);

    public static OperationParameter ShaderLimit { get; } = new(
        "--limit",
        "integer",
        false,
        "Maximum shader rows requested in one page. Because shader rows vary in " +
        "serialized width, the response may return a shorter stable prefix to " +
        "stay within the 1 MiB output bound; continue from nextCursor.",
        Default: "20",
        Minimum: 1,
        Maximum: ContractLimits.MaximumShaderPageLimit);

    public static OperationParameter EventSearchLimit { get; } = new(
        "--limit",
        "integer",
        false,
        "Maximum matching events to return. Kept small because an event name " +
        "may contain expanded API structures and arrays.",
        Default: "20",
        Minimum: 1,
        Maximum: ContractLimits.MaximumEventSearchPageLimit);

    public static OperationParameter EventOrdinal { get; } = new(
        "--event-ordinal",
        "integer",
        false,
        "Zero-based preorder ordinal of the target event, as returned by " +
        "trace.events or resolve-event. Exactly one of --event-ordinal or " +
        "--event-path is required.",
        Minimum: 0,
        ExclusiveGroup: ScopeGroup);

    public static OperationParameter EventPath { get; } = new(
        "--event-path",
        "string",
        false,
        "Dotted tree path of the target event, for example 0.2.12.71.0. " +
        "Exactly one of --event-ordinal or --event-path is required.",
        ExclusiveGroup: ScopeGroup);

    public static OperationParameter CaptureEventOrdinal { get; } = new(
        "--event-ordinal",
        "integer",
        false,
        "Zero-based preorder ordinal returned by capture.event-outline. Exactly one " +
        "of --event-ordinal or --event-path is required.",
        Minimum: 0,
        ExclusiveGroup: ScopeGroup);

    public static OperationParameter CaptureEventPath { get; } = new(
        "--event-path",
        "string",
        false,
        "Dotted hierarchy path returned by capture.event-outline. Exactly one of " +
        "--event-ordinal or --event-path is required.",
        ExclusiveGroup: ScopeGroup);

    public static OperationParameter CaptureObjectSourceOrdinal { get; } = new(
        "--source-ordinal",
        "integer",
        true,
        "Exact source ordinal returned by capture.objects.",
        Minimum: 0);

    public static OperationParameter CaptureTargetOrdinal { get; } = new(
        "--target-ordinal",
        "integer",
        true,
        "Exact zero-based target row ordinal returned by capture.current-targets for the same event.",
        Minimum: 0);

    public static OperationParameter PixelX { get; } = new(
        "--x", "integer", true,
        "Zero-based target pixel X coordinate.", Minimum: 0);

    public static OperationParameter PixelY { get; } = new(
        "--y", "integer", true,
        "Zero-based target pixel Y coordinate.", Minimum: 0);

    public static OperationParameter RequiredEventOrdinal { get; } = new(
        "--event-ordinal",
        "integer",
        true,
        "Zero-based preorder ordinal of the target pass/marker range.",
        Minimum: 0);

    public static OperationParameter MetricTable { get; } = new(
        "--table",
        "string",
        false,
        "Exact Warp Metrics table name. Repeatable; omit for every table.",
        Repeatable: true);

    public static OperationParameter ShaderHash { get; } = new(
        "--shader-hash",
        "string",
        false,
        "Shader hash as 0x followed by 16 hexadecimal digits.");

    public static OperationParameter RequiredShaderHash { get; } = new(
        "--shader-hash",
        "string",
        true,
        "Shader hash as 0x followed by 16 hexadecimal digits.");

    public static OperationParameter ShaderStage { get; } = new(
        "--shader-stage",
        "string",
        true,
        "Exact semantic shader stage returned by trace.range-shaders, for example Pixel or Compute.");

    public static OperationParameter ShaderOccurrence { get; } = new(
        "--shader-occurrence",
        "integer",
        false,
        "Zero-based index among shaders sharing the same stage and hash in this range. " +
        "The first occurrence is 0.",
        Default: "0",
        Minimum: 0);

    public static OperationParameter RangeNameContains { get; } = new(
        "--name-contains",
        "string",
        false,
        "Case-insensitive range-name substring. Omit to consider every selected-grain range.");

    public static OperationParameter EventNameContains { get; } = new(
        "--name-contains",
        "string",
        true,
        "Case-insensitive substring of the exact Event List description or API command name.");

    public static OperationParameter CaptureNameContains { get; } = new(
        "--name-contains",
        "string",
        false,
        "Case-insensitive substring of a captured function or object name.");

    public static OperationParameter CaptureObjectType { get; } = new(
        "--type",
        "string",
        false,
        "Exact API object type returned by capture.objects. Repeatable; omit for every type.",
        Repeatable: true);

    public static OperationParameter TopShaders { get; } = new(
        "--top-shaders",
        "integer",
        false,
        "Maximum shaders to return, ordered by sample count. The result reports " +
        "sample coverage and explicit truncation. Requires shaders in --sections (explicitly add --sections shaders or metrics,shaders for compare-ranges).",
        Default: "5",
        Minimum: 1,
        Maximum: 100);

    public static OperationParameter SourceView { get; } = new(
        "--view", "string", true,
        "One source view to rank. Coverage and sample totals apply only to this view, never across correlated views.",
        AllowedValues: ["dxil", "sass", "hlsl", "source"]);

    public static OperationParameter SourceViewOccurrence { get; } = new(
        "--view-occurrence", "integer", false,
        "Zero-based occurrence of the requested source view.", Default: "0", Minimum: 0);

    public static OperationParameter MetricNameContains { get; } = new(
        "--name-contains", "string", false,
        "Case-insensitive metric name substring. Exactly one of --name-contains or --source-ordinal is required.",
        ExclusiveGroup: "metricSelector");

    public static OperationParameter MetricSourceOrdinal { get; } = new(
        "--source-ordinal", "integer", false,
        "Exact source ordinal returned for this scope's metric. Exactly one of --name-contains or --source-ordinal is required.",
        Minimum: 0, ExclusiveGroup: "metricSelector");

    public static OperationParameter BestEffort { get; } = new(
        "--best-effort", "flag", false,
        "Return succeeded sections and per-section errors under sectionErrors instead of failing the whole inspect-pass when one section fails.");

    public static OperationParameter ActionOnly { get; } = new(
        "--action-only", "flag", false,
        "Exclude high-noise barrier and state-binding calls (e.g. ResourceBarrier, SetDescriptorHeaps, Set*Root*, SetPipelineState) while keeping draws, dispatches, DispatchRays, SetPipelineState1, copies, clears and markers.");

    public static OperationParameter AroundEventOrdinal { get; } = new(
        "--around-event-ordinal", "integer", false,
        "Return a bounded window of events centered around this zero-based preorder ordinal (uses --before and --after). Mutually exclusive with --cursor and --within-event-ordinal.",
        Minimum: 0);

    public static OperationParameter BeforeCount { get; } = new(
        "--before", "integer", false,
        "Events before --around-event-ordinal to include.",
        Default: "5", Minimum: 0, Maximum: 200);

    public static OperationParameter AfterCount { get; } = new(
        "--after", "integer", false,
        "Events after --around-event-ordinal to include.",
        Default: "15", Minimum: 0, Maximum: 200);

    public static OperationParameter EventListNameContains { get; } = new(
        "--name-contains", "string", false,
        "Case-insensitive substring of the Event List description.");

    public static OperationParameter SampledOnly { get; } = new(
        "--sampled-only", "flag", false,
        "Return only shaders with SampleCount > 0.");

    public static OperationParameter ShaderSort { get; } = new(
        "--sort", "string", false,
        "Shader ordering: preorder (default) or samples-desc.",
        Default: "preorder", AllowedValues: ["preorder", "samples-desc"]);

    public static OperationParameter StageContains { get; } = new(
        "--stage-contains", "string", false,
        "Case-insensitive substring filter on shader stage (e.g. ray, closest, compute, pixel).");

    public static OperationParameter CounterScope { get; } = new(
        "--scope", "string", false,
        "Exported counter table to read: regimes (GPUTRACE_REGIMES.xls, default) or frame (whole-frame GPUTRACE_FRAME.xls for captures without debug markers).",
        Default: "regimes", AllowedValues: ["regimes", "frame"]);

    public static OperationParameter CommandsFile { get; } = new(
        "--commands-file", "path", true,
        "UTF-8 JSON file (or '-' for stdin) with {commands:[{id?,operation,args:[]}]}, 1..64 commands, at most 128 KiB.");

    public static OperationParameter KeepSession { get; } = new(
        "--keep-session", "flag", false,
        "Keep the Viewer session warm after batch finishes instead of closing it automatically.");

    public static OperationParameter StopOnError { get; } = new(
        "--stop-on-error", "flag", false,
        "Stop executing remaining batch commands after the first failed command.");
}
