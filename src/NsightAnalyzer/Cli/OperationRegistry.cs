using NsightAnalyzer.Contracts;
using NsightAnalyzer.Operations;
using NsightAnalyzer.Wrappers;

namespace NsightAnalyzer.Cli;

internal sealed record OperationDefinition(
    OperationDescriptor Descriptor,
    Func<ParsedCommand, Task<OperationResult>> Handler,
    bool Discoverable = true);

internal static class OperationRegistry
{
    private static readonly IReadOnlyList<OperationDefinition> Definitions =
    [
        new(new("match-queue-sync", SchemaVersion.V2, "readOnly", true, "verified",
            "Joins exact Wait/Signal facts across queues.",
            "match-queue-sync <trace> [--cursor N] [--limit N]", "wrapper", Parameters:
            [OperationParameters.Trace, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            c => MatchQueueSynchronizationWrapper.ExecuteAsync(c.TracePath!, c.ViewerPath, c.TimeoutMs, c.Cursor, c.Limit)),
        new(new("trace.timeline-metrics", SchemaVersion.V2, "readOnly", true, "verified",
            "Lists Timeline curve identities and availability.",
            "trace.timeline-metrics <trace> [--cursor N] [--limit N]", Parameters:
            [OperationParameters.Trace, OperationParameters.Cursor, OperationParameters.TimelineLimit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            c => TraceTimelineMetricsOperation.ExecuteAsync(c.TracePath!, c.ViewerPath, c.TimeoutMs, c.Cursor, c.Limit)),
        new(new("trace.timeline-samples", SchemaVersion.V2, "readOnly", true, "verified",
            "Reads raw curve samples and mapped display times.",
            "trace.timeline-samples <trace> --metric-key <key> [--cursor N] [--limit N]", Parameters:
            [OperationParameters.Trace, OperationParameters.TimelineMetricKey, OperationParameters.Cursor, OperationParameters.TimelineLimit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            c => TraceTimelineSamplesOperation.ExecuteAsync(c.TracePath!, c.ViewerPath, c.TimeoutMs, c.TimelineMetricKey!, c.Cursor, c.Limit)),
        new(new("trace.context-intervals", SchemaVersion.V2, "readOnly", true, "verified",
            "Reads Context intervals and process labels.",
            "trace.context-intervals <trace> [--cursor N] [--limit N]", Parameters:
            [OperationParameters.Trace, OperationParameters.Cursor, OperationParameters.TimelineLimit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            c => TraceContextIntervalsOperation.ExecuteAsync(c.TracePath!, c.ViewerPath, c.TimeoutMs, c.Cursor, c.Limit)),
        new(new("trace.queue-sync-events", SchemaVersion.V2, "readOnly", true, "verified",
            "Reads complete Wait/Signal records and identities.",
            "trace.queue-sync-events <trace> [--cursor N] [--limit N]", Parameters:
            [OperationParameters.Trace, OperationParameters.Cursor, OperationParameters.TimelineLimit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            c => TraceQueueSyncEventsOperation.ExecuteAsync(c.TracePath!, c.ViewerPath, c.TimeoutMs, c.Cursor, c.Limit)),
        new(
            new(
                "version", SchemaVersion.V2, "readOnly", false, "verified",
                "Returns this CLI build, revision and content fingerprint without opening the Viewer.",
                "version", "discovery", Parameters: [OperationParameters.Pretty]),
            _ => Task.FromResult(VersionOperation.Execute())),
        new(
            new(
                "doctor", SchemaVersion.V2, "readOnly", false, "implemented",
                "Checks local dependencies and workspace paths without launching Viewer; runtime decoder validation remains pending.",
                "doctor [--viewer <path>] [--replayer <path>]", "discovery",
                Parameters: [OperationParameters.Viewer, OperationParameters.Replayer, OperationParameters.Pretty]),
            command => Task.FromResult(DoctorOperation.Execute(
                command.ViewerPath, command.ReplayerPath))),
        new(
            new(
                "describe", SchemaVersion.V2, "readOnly", false, "verified",
                "Returns parameters and defaults for one operation without opening the Viewer.",
                "describe <operation>", "discovery",
                Parameters: [new("<operation>", "string", true, "Operation id from capabilities."), OperationParameters.Pretty]),
            command => Task.FromResult(DescribeOperation(command.DescribedOperation!))),
        new(
            new(
                "capabilities",
                SchemaVersion.V2,
                "readOnly",
                false,
                "verified",
                "Returns the currently callable GPU Trace and Graphics Capture operation catalog.",
                "capabilities [--detail]",
                Parameters: [OperationParameters.Detail, OperationParameters.Pretty]),
            command => Task.FromResult(
                CapabilitiesOperation.Execute(GetPublicDescriptors(), command.Detail))),
        new(
            new(
                "capture.info",
                SchemaVersion.V2,
                "readOnly",
                false,
                "verified",
                "Returns capture identity and whitelisted producer metadata through the exact official ngfx-replay metadata CLI.",
                "capture.info <capture> [--identity-mode localWeak|sha256] [--replayer <path>]",
                Parameters: [OperationParameters.Capture,
                    new("--identity-mode", "string", false, "How the capture snapshot is identified.",
                        Default: "localWeak", AllowedValues: ["localWeak", "sha256"]),
                    OperationParameters.Replayer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureInfoOperation.ExecuteAsync(
                command.TracePath!, command.ReplayerPath, command.TimeoutMs, command.IdentityMode)),
        new(
            new(
                "capture.events",
                SchemaVersion.V2,
                "readOnly",
                false,
                "verified",
                "Returns a stable page of captured API function identities without starting GPU replay.",
                "capture.events <capture> [--name-contains S] [--cursor N] [--limit N] [--replayer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureNameContains,
                    OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Replayer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventsOperation.ExecuteAsync(
                command.TracePath!, command.ReplayerPath, command.TimeoutMs,
                command.Cursor, command.Limit, command.RangeNameContains)),
        new(
            new(
                "capture.objects",
                SchemaVersion.V2,
                "readOnly",
                false,
                "verified",
                "Returns the captured API object catalog and a stable filtered object page without starting GPU replay.",
                "capture.objects <capture> [--type <exact>...] [--name-contains S] [--cursor N] [--limit N] [--replayer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureObjectType,
                    OperationParameters.CaptureNameContains, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.Replayer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureObjectsOperation.ExecuteAsync(
                command.TracePath!, command.ReplayerPath, command.TimeoutMs,
                command.Cursor, command.Limit, command.CaptureObjectTypes ?? [],
                command.RangeNameContains)),
        new(
            new(
                "capture.object-details", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns one exact capture object's complete bounded property tree and paged event usages.",
                "capture.object-details <capture> --source-ordinal N [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureObjectSourceOrdinal,
                    OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureObjectDetailsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.MetricSourceOrdinal!.Value, command.Cursor, command.Limit)),
        new(
            new(
                "capture.event-outline",
                SchemaVersion.V2,
                "readOnly",
                true,
                "verified",
                "Returns the stable Offline Replay event hierarchy with exact CaptureEventKeys, marker nesting and API-call identity.",
                "capture.event-outline <capture> [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.Cursor,
                    OperationParameters.Limit, OperationParameters.CaptureViewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventOutlineOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.Cursor, command.Limit)),
        new(
            new(
                "capture.event-parameters",
                SchemaVersion.V2,
                "readOnly",
                true,
                "verified",
                "Returns the complete typed Offline Replay parameter tree for one exact CaptureEventKey.",
                "capture.event-parameters <capture> (--event-ordinal N|--event-path P) [--viewer <path>]",
                Parameters: [OperationParameters.Capture,
                    OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath,
                    OperationParameters.CaptureViewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventParametersOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath)),
        new(
            new(
                "capture.event-state", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns paged Offline Replay API state tables for one exact capture event.",
                "capture.event-state <capture> (--event-ordinal N|--event-path P) [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventFactsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath, "state", "capture.event-state/v1",
                command.Cursor, command.Limit)),
        new(
            new(
                "capture.event-bindings", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns paged shader-stage buffer, image and sampler bindings for one exact capture event.",
                "capture.event-bindings <capture> (--event-ordinal N|--event-path P) [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventFactsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath, "bindings", "capture.event-bindings/v1",
                command.Cursor, command.Limit)),
        new(
            new(
                "capture.event-shaders", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns bound shader-stage object identities and explicit source/bytecode/usage availability.",
                "capture.event-shaders <capture> (--event-ordinal N|--event-path P) [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventFactsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath, "shaders", "capture.event-shaders/v1",
                command.Cursor, command.Limit)),
        new(
            new(
                "capture.current-targets", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns current color/depth target metadata for one exact capture event; contents remain unavailable.",
                "capture.current-targets <capture> (--event-ordinal N|--event-path P) [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventFactsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath, "targets", "capture.current-targets/v1",
                command.Cursor, command.Limit)),
        new(
            new(
                "capture.export-current-target", SchemaVersion.V2,
                "writesLocalArtifacts", true, "verified",
                "Starts bounded Live Replay, opens one exact current target, uses Resource Viewer's built-in PNG export, then stops replay and retains the artifact.",
                "capture.export-current-target <capture> (--event-ordinal N|--event-path P) --target-ordinal N [--viewer <path>]",
                Parameters: [OperationParameters.Capture,
                    OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath,
                    OperationParameters.CaptureTargetOrdinal,
                    OperationParameters.CaptureViewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureLiveTargetExportOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath,
                command.CaptureTargetOrdinal!.Value)),
        new(
            new(
                "capture.current-target-pixel", SchemaVersion.V2,
                "readOnly", true, "verified",
                "Returns exact raw and post-processed channel values for one pixel of one current target through bounded Live Replay.",
                "capture.current-target-pixel <capture> (--event-ordinal N|--event-path P) --target-ordinal N --x N --y N [--viewer <path>]",
                Parameters: [OperationParameters.Capture,
                    OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath,
                    OperationParameters.CaptureTargetOrdinal,
                    OperationParameters.PixelX,
                    OperationParameters.PixelY,
                    OperationParameters.CaptureViewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureLiveTargetPixelOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath,
                command.CaptureTargetOrdinal!.Value,
                command.PixelX!.Value,
                command.PixelY!.Value)),
        new(
            new(
                "capture.event-resources", SchemaVersion.V2, "readOnly", true, "verified",
                "Returns paged bound/target resource descriptions with explicit placement, aliasing and content availability.",
                "capture.event-resources <capture> (--event-ordinal N|--event-path P) [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Capture, OperationParameters.CaptureEventOrdinal,
                    OperationParameters.CaptureEventPath, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.CaptureViewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CaptureEventFactsOperation.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs,
                command.EventOrdinal, command.EventPath, "resources", "capture.event-resources/v1",
                command.Cursor, command.Limit)),
        new(
            new(
                "trace.info",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns trace identity and verifies the pinned Viewer decoder/bridge.",
                "trace.info <trace> [--identity-mode localWeak|sha256] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, new("--identity-mode", "string", false, "How the trace snapshot is identified.", Default: "localWeak", AllowedValues: ["localWeak", "sha256"]), OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceInfoOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.IdentityMode)),
        new(
            new(
                "trace.metadata", SchemaVersion.V2, "readOnly", true, "implemented",
                "Returns capture-time device, driver, producer and settings fields from the decoded report, separately from the current decoder.",
                "trace.metadata <trace> [--cursor N] [--limit N] [--detail] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit,
                    OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceMetadataOperation.ExecuteAsync(command.TracePath!, command.ViewerPath,
                command.TimeoutMs, command.Cursor, command.Limit)),
        new(
            new(
                "trace.events",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns a bounded page of semantic Event List facts and exact EventKeys, with optional ancestor, substring, action-only or around-ordinal context filters.",
                "trace.events <trace> [--within-event-ordinal N] [--name-contains S] [--action-only] [--around-event-ordinal N [--before N] [--after N]] [--cursor N] [--limit N] [--detail] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, new("--within-event-ordinal", "integer", false, "Restrict events to strict descendants of this exact ancestor ordinal.", Minimum: 0), OperationParameters.EventListNameContains, OperationParameters.ActionOnly, OperationParameters.AroundEventOrdinal, OperationParameters.BeforeCount, OperationParameters.AfterCount, OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceEventsOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.Cursor,
                command.Limit,
                command.WithinEventOrdinal,
                command.RangeNameContains,
                command.ActionOnly,
                command.AroundEventOrdinal,
                command.BeforeCount,
                command.AfterCount)),
        new(
            new(
                "trace.outline",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns the range-grain skeleton: every pass/marker and command-list range with its timing, without per-draw noise.",
                "trace.outline <trace> [--grain marker|container|all] [--cursor N] [--limit N] [--detail] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, new("--grain", "string", false, "Which range kind to return. 'marker' is the caller's own instrumentation; 'container' is the D3D12 objects and calls that structure the capture. Filtered in the decoder, so a narrower grain costs fewer pages.", Default: "all", AllowedValues: ["marker", "container", "all"]), OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceOutlineOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.Cursor,
                command.Limit,
                command.Grain)),
        new(
            new(
                "trace.event-parameters",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns structured parameters for one exact EventKey.",
                "trace.event-parameters <trace> (--event-ordinal N|--event-path P)",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceEventParametersOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath)),
        new(
            new(
                "trace.range-metric-catalog",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns compact Warp Metrics table and column identities for one exact pass/marker range.",
                "trace.range-metric-catalog <trace> (--event-ordinal N|--event-path P) " +
                "[--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRangeMetricCatalogOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.range-metrics",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns long-form Warp Metrics for one exact pass/marker EventKey.",
                "trace.range-metrics <trace> (--event-ordinal N|--event-path P) " +
                "[--table <exact>] [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.MetricTable, OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRangeMetricsOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.MetricTables,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.range-shaders",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns paged static/dynamic shader facts for one exact range.",
                "trace.range-shaders <trace> (--event-ordinal N|--event-path P) " +
                "[--shader-hash H] [--shader-occurrence N] [--sampled-only] [--sort preorder|samples-desc] [--stage-contains S] [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.ShaderHash, OperationParameters.ShaderOccurrence with { Default = null, Description = "Zero-based occurrence within each stage/hash; requires --shader-hash. Omit to return every matching occurrence." }, OperationParameters.SampledOnly, OperationParameters.ShaderSort, OperationParameters.StageContains, OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.ShaderLimit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRangeShadersOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.ShaderHash,
                command.ShaderOccurrence,
                command.Cursor,
                command.Limit,
                command.SampledOnly,
                command.ShaderSort,
                command.StageContains)),
        new(
            new(
                "trace.shader-profile",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns one exact shader's static, sampled, instruction and stall profile.",
                "trace.shader-profile <trace> (--event-ordinal N|--event-path P) " +
                "--shader-stage S --shader-hash H [--shader-occurrence N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.ShaderStage, OperationParameters.RequiredShaderHash, OperationParameters.ShaderOccurrence, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceShaderProfileOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.ShaderStage!,
                command.ShaderHash!,
                command.ShaderOccurrence ?? 0)),
        new(
            new(
                "trace.range-instruction-mix",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns range-level instruction categories, instruction counts, samples, and stalls.",
                "trace.range-instruction-mix <trace> " +
                "(--event-ordinal N|--event-path P) [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRangeInstructionMixOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.shader-source",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns paged DXIL/SASS-correlated hotspot rows for one exact shader.",
                "trace.shader-source <trace> (--event-ordinal N|--event-path P) " +
                "--shader-stage S --shader-hash H [--shader-occurrence N] [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.ShaderStage, OperationParameters.RequiredShaderHash, OperationParameters.ShaderOccurrence, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceShaderSourceOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.ShaderStage!,
                command.ShaderHash!,
                command.ShaderOccurrence ?? 0,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.shader-source-relations",
                SchemaVersion.V2, "readOnly", true, "implemented",
                "Returns the decoded instruction categories and producer/consumer locations for one exact DXIL line. Dependency samples are not elapsed time.",
                "trace.shader-source-relations <trace> (--event-ordinal N|--event-path P) --shader-stage S --shader-hash H --source-line N [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath,
                    OperationParameters.ShaderStage, OperationParameters.RequiredShaderHash, OperationParameters.ShaderOccurrence,
                    new("--source-line", "integer", true, "Exact DXIL instruction line number from trace.shader-source.", Minimum: 1, Maximum: 1000000),
                    OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath,
                    OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceShaderSourceRelationsOperation.ExecuteAsync(command.TracePath!, command.ViewerPath,
                command.TimeoutMs, command.EventOrdinal, command.EventPath, command.ShaderStage!, command.ShaderHash!,
                command.ShaderOccurrence ?? 0, command.SourceLine!.Value, command.Cursor, command.Limit)),
        new(
            new(
                "trace.rt-live-state",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns the RT Live State view's TraceRay call sites of one exact ray-tracing shader: live state bytes/values per calling context and each live value.",
                "trace.rt-live-state <trace> (--event-ordinal N|--event-path P) " +
                "--shader-stage S --shader-hash H [--shader-occurrence N] [--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.ShaderStage with { Description = "Exact ray-tracing shader stage returned by trace.range-shaders, for example Ray Generation, Closest Hit or Miss." }, OperationParameters.RequiredShaderHash, OperationParameters.ShaderOccurrence, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRtLiveStateOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.ShaderStage!,
                command.ShaderHash!,
                command.ShaderOccurrence ?? 0,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.analysis",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns Viewer Trace Analysis ranges, top issues, and annotations.",
                "trace.analysis <trace> (--event-ordinal N|--event-path P) " +
                "[--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceAnalysisOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "trace.counter-catalog",
                SchemaVersion.V2,
                "writesLocalArtifacts",
                true,
                "implemented",
                "Exports and returns the raw GPU counter column catalog.",
                "trace.counter-catalog <trace> (--event-ordinal N|--event-path P) " +
                "[--scope regimes|frame] [--cursor N] [--limit N] [--viewer <path>]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, OperationParameters.CounterScope, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceCounterCatalogOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.Cursor,
                command.Limit,
                command.CounterScope)),
        new(
            new(
                "trace.range-counters",
                SchemaVersion.V2,
                "writesLocalArtifacts",
                true,
                "implemented",
                "Exports exact raw counter values by exported range or frame name.",
                "trace.range-counters <trace> (--event-ordinal N|--event-path P) " +
                "--counter <exact> [--counter <exact>...] [--range <exact>...] [--scope regimes|frame] " +
                "[--cursor N] [--limit N]",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath, new("--counter", "string", true, "Exact counter column name. Repeatable.", Repeatable: true), new("--range", "string", false, "Exact exported range or frame name. Repeatable; omit for every row.", Repeatable: true), OperationParameters.CounterScope, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => TraceRangeCountersOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal,
                command.EventPath,
                command.CounterNames,
                command.RangeNames,
                command.Cursor,
                command.Limit,
                command.CounterScope)),
        new(
            new(
                "find-events",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns bounded matching Event List candidates in preorder, with exact EventKeys and shared ancestor context.",
                "find-events <trace> --name-contains S [--within-event-ordinal N] " +
                "[--cursor N] [--limit N] [--detail] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.EventNameContains, new("--within-event-ordinal", "integer", false, "Restrict candidates to strict descendants of this exact ancestor ordinal.", Minimum: 0), OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.EventSearchLimit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => FindEventsWrapper.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.RangeNameContains!,
                command.WithinEventOrdinal,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "find-ranges",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns bounded range candidates ordered by Viewer duration, with exact EventKeys and shared ancestor context.",
                "find-ranges <trace> [--name-contains S] [--grain marker|container|all] " +
                "[--within-event-ordinal N] [--cursor N] [--limit N] [--detail] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.RangeNameContains, new("--grain", "string", false, "Which range kind to consider.", Default: "marker", AllowedValues: ["marker", "container", "all"]), new("--within-event-ordinal", "integer", false, "Restrict candidates to strict descendants of this exact ancestor ordinal.", Minimum: 0), OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => FindRangesWrapper.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.RangeNameContains,
                command.Grain,
                command.WithinEventOrdinal,
                command.Cursor,
                command.Limit)),
        new(
            new(
                "resolve-event",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Resolves one explicit exact-name occurrence to an EventKey by stable preorder scan.",
                "resolve-event <trace> --event-name <exact> --event-occurrence N " +
                "[--event-name-mode exact|contains] [--within-event-ordinal N] " +
                "[--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, new("--event-name", "string", true, "Event description to match. Exact and case-sensitive unless --event-name-mode is contains."), new("--event-name-mode", "string", false, "How --event-name is matched. contains is case-insensitive substring matching and is refused when it spans more than one distinct name.", Default: "exact", AllowedValues: ["exact", "contains"]), new("--event-occurrence", "integer", true, "Zero-based index among events sharing the exact name. The first occurrence is 0; a name matched N times accepts 0..N-1.", Minimum: 0), new("--within-event-ordinal", "integer", false, "Restrict the scan to the subtree of this exact ancestor ordinal.", Minimum: 0), OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => ResolveEventWrapper.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventName!,
                command.EventOccurrence!.Value,
                command.WithinEventOrdinal,
                command.EventNameContains)),
        new(
            new(
                "find-metrics", SchemaVersion.V2, "readOnly", true, "implemented",
                "Returns a bounded metric page matching an explicit name substring or exact source ordinal within one range.",
                "find-metrics <trace> --event-ordinal N (--name-contains S|--source-ordinal N) " +
                "[--table <exact>...] [--cursor N] [--limit N] [--detail]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.RequiredEventOrdinal,
                    OperationParameters.MetricNameContains, OperationParameters.MetricSourceOrdinal,
                    OperationParameters.MetricTable, OperationParameters.Detail, OperationParameters.Cursor,
                    OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs,
                    OperationParameters.Pretty]),
            command => FindMetricsWrapper.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs, command.EventOrdinal!.Value,
                command.MetricTables, command.RangeNameContains, command.MetricSourceOrdinal,
                command.Cursor, command.Limit)),
        new(
            new(
                "find-source-hotspots", SchemaVersion.V2, "readOnly", true, "implemented",
                "Ranks sampled source rows within one explicit shader source view, preserving exact row identities and view-local coverage.",
                "find-source-hotspots <trace> (--event-ordinal N|--event-path P) " +
                "--shader-stage S --shader-hash H [--shader-occurrence N] " +
                "--view dxil|sass|hlsl|source [--view-occurrence N] [--cursor N] [--limit N]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.EventOrdinal, OperationParameters.EventPath,
                    OperationParameters.ShaderStage, OperationParameters.RequiredShaderHash, OperationParameters.ShaderOccurrence,
                    OperationParameters.SourceView, OperationParameters.SourceViewOccurrence,
                    OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => SourceHotspotsWrapper.ExecuteAsync(
                command.TracePath!, command.ViewerPath, command.TimeoutMs, command.EventOrdinal, command.EventPath,
                command.ShaderStage!, command.ShaderHash!, command.ShaderOccurrence ?? 0,
                command.SourceView!, command.SourceViewOccurrence, command.Cursor, command.Limit)),
        new(
            new(
                "inspect-pass",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Returns a metric page and shader Top-N for one exact pass/marker; optional sections are read only when requested.",
                "inspect-pass <trace> --event-ordinal N [--sections timing|metrics|shaders|instruction-mix[,..]] " +
                "[--table <exact>...] [--top-shaders N] [--best-effort] [--cursor N] [--limit N] [--detail] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.RequiredEventOrdinal, OperationParameters.MetricTable, OperationParameters.TopShaders, OperationParameters.InspectSections, OperationParameters.BestEffort, OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.ShaderPdbPath, OperationParameters.ShaderSourcePath, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => InspectPassWrapper.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal!.Value,
                command.MetricTables,
                command.TopShaderCount,
                command.Cursor,
                command.Limit,
                command.Sections,
                command.BestEffort)),
        new(
            new(
                "compare-ranges",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Computes exact target-minus-baseline deltas across two inspected ranges.",
                "compare-ranges <target-trace> --event-ordinal N " +
                "[--baseline-trace <trace>] --baseline-event-ordinal N " +
                "[--sections timing|metrics|shaders|instruction-mix[,..]] [--table <exact>...] " +
                "[--top-shaders N (requires shaders section)] [--include-unchanged] " +
                "[--cursor N] [--limit N] [--detail] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.RequiredEventOrdinal, new("--baseline-trace", "path", false, "Baseline report for a cross-trace comparison.", Default: "the target trace"), new("--baseline-event-ordinal", "integer", true, "Zero-based preorder ordinal of the baseline range.", Minimum: 0), OperationParameters.MetricTable, OperationParameters.TopShaders, OperationParameters.Sections, new("--include-unchanged", "flag", false, "Include unchanged metric deltas; the default delta page contains changed and unmatched facts only."), OperationParameters.Detail, OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CompareRangesWrapper.ExecuteAsync(
                command.TracePath!,
                command.BaselineTracePath ?? command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal!.Value,
                command.BaselineEventOrdinal!.Value,
                command.MetricTables,
                command.TopShaderCount,
                command.Cursor,
                command.Limit,
                command.Sections,
                command.IncludeUnchanged)),
        new(
            new(
                "compare-timings", SchemaVersion.V2, "readOnly", true, "implemented",
                "Compares only the current page of explicit target/baseline range pairs. Summaries cover that page, grouped by exact context or caller-declared sampleGroup.",
                "compare-timings <target-trace> [--baseline-trace <trace>] --pairs-file <json> " +
                "[--cursor N] [--limit N] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace,
                    new("--baseline-trace", "path", false, "Baseline report for the explicit pairs.", Default: "the target trace"),
                    new("--pairs-file", "path", true,
                        "Local UTF-8 JSON {pairs:[{targetEventOrdinal:N,baselineEventOrdinal:N,label?:string,sampleGroup?:string}]}; 1..32 pairs, at most 64 KiB. label/sampleGroup are caller metadata, at most 120 characters each; sampleGroup must be nonblank. Default summary grouping uses both endpoints' parent paths, object, thread, description and depth. Explicit sampleGroup allows cross-frame grouping but requires matching names/depths."),
                    OperationParameters.Cursor, OperationParameters.Limit, OperationParameters.Viewer,
                    OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => BatchTimingWrapper.ExecuteAsync(
                command.TracePath!, command.BaselineTracePath ?? command.TracePath!, command.PairsFile!,
                command.ViewerPath, command.TimeoutMs, command.Cursor, command.Limit)),
        new(
            new(
                "compare-frame-timing",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Aligns two explicit same-trace frame events with Trace Analysis and Present timing, then computes exact display-based deltas.",
                "compare-frame-timing <trace> --event-ordinal N --target-frame-index N " +
                "--baseline-event-ordinal N --baseline-frame-index N " +
                "--analysis-seed-event-ordinal N --present-queue-event-ordinal N " +
                "[--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.RequiredEventOrdinal, new("--target-frame-index", "integer", true, "Trace Analysis frame index of the target event; frame zero lacks a preceding Present.", Minimum: 1), new("--baseline-event-ordinal", "integer", true, "Zero-based preorder ordinal of the baseline frame event.", Minimum: 0), new("--baseline-frame-index", "integer", true, "Trace Analysis frame index of the baseline event; frame zero lacks a preceding Present.", Minimum: 1), new("--analysis-seed-event-ordinal", "integer", true, "Ordinal of a real pass/marker used to seed Trace Analysis.", Minimum: 0), new("--present-queue-event-ordinal", "integer", true, "Ordinal of the queue event containing Present commands.", Minimum: 0), OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => CompareFrameTimingWrapper.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs,
                command.EventOrdinal!.Value,
                command.TargetFrameIndex!.Value,
                command.BaselineEventOrdinal!.Value,
                command.BaselineFrameIndex!.Value,
                command.AnalysisSeedEventOrdinal!.Value,
                command.PresentQueueEventOrdinal!.Value)),
        new(
            new(
                "batch",
                SchemaVersion.V2,
                "readOnly",
                true,
                "implemented",
                "Runs multiple GPU Trace operations in one warm Viewer session, deduplicates provenance/warnings, and closes the session on exit unless --keep-session is set.",
                "batch <trace> --commands-file <json|-> [--keep-session] [--stop-on-error] [--detail] [--viewer <path>]",
                "wrapper",
                Parameters: [OperationParameters.Trace, OperationParameters.CommandsFile, OperationParameters.KeepSession, OperationParameters.StopOnError, OperationParameters.Detail, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => BatchRunner.ExecuteAsync(command)),
        new(
            new(
                "viewer-session.open",
                SchemaVersion.V2,
                "transport",
                true,
                "implemented",
                "Starts or reuses the Viewer session for one exact trace snapshot and returns once its report is loaded, so later operations skip the Viewer start and report load. Returns no trace facts.",
                "viewer-session.open <trace> [--viewer <path>] [--session-idle-timeout-ms N]",
                "transport",
                Parameters: [OperationParameters.Trace, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => ViewerSessionOpenOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs)),
        new(
            new(
                "viewer-session.close",
                SchemaVersion.V2,
                "transport",
                false,
                "implemented",
                "Closes the reusable Viewer transport for one exact trace snapshot.",
                "viewer-session.close <trace> [--viewer <path>]",
                "transport",
                Parameters: [OperationParameters.Trace, OperationParameters.Viewer, OperationParameters.TimeoutMs, OperationParameters.Pretty]),
            command => ViewerSessionCloseOperation.ExecuteAsync(
                command.TracePath!,
                command.ViewerPath,
                command.TimeoutMs),
            Discoverable: false),
    ];

    public static bool IsKnown(string operation) =>
        Definitions.Any(definition =>
            definition.Descriptor.Id.Equals(operation, StringComparison.Ordinal));

    public static bool OpensViewer(string operation) =>
        Definitions.FirstOrDefault(definition =>
            definition.Descriptor.Id.Equals(operation, StringComparison.Ordinal))
            ?.Descriptor.OpensViewer ?? false;

    public static OperationResult Describe(bool detail = false) =>
        CapabilitiesOperation.Execute(GetPublicDescriptors(), detail);

    public static OperationResult DescribeOperation(string operation)
    {
        var definition = Definitions.FirstOrDefault(item => item.Descriptor.Id == operation);
        return definition is null
            ? OperationResult.Failure(ErrorCategory.InvalidInput, "cli.operation_unknown",
                $"Unknown operation '{operation}'.")
            : OperationResult.Success(PublicDescriptor(definition.Descriptor));
    }

    internal static OperationParameter? ParameterFor(string operation, string name)
    {
        if (name == "--workspace") return OperationParameters.Workspace;
        if (name == "--session-idle-timeout-ms") return OperationParameters.SessionIdleTimeout;
        if (name == "--compact") return OperationParameters.Compact;
        return Definitions.FirstOrDefault(item => item.Descriptor.Id == operation)?
            .Descriptor.Parameters?.FirstOrDefault(item => item.Name == name);
    }

    public static Task<OperationResult> ExecuteAsync(ParsedCommand command) =>
        Definitions.Single(definition =>
            definition.Descriptor.Id.Equals(
                command.Operation, StringComparison.Ordinal)).Handler(command);

    private static IReadOnlyList<OperationDescriptor> GetPublicDescriptors() =>
        Definitions
            .Where(definition => definition.Discoverable)
            .Select(definition => PublicDescriptor(definition.Descriptor))
            .ToArray();

    private static OperationDescriptor PublicDescriptor(OperationDescriptor descriptor)
    {
        var parameters = descriptor.Parameters ?? [];
        var constraints = new List<OperationOptionConstraint>();
        foreach (var group in parameters.Where(item => item.ExclusiveGroup is not null)
                     .GroupBy(item => item.ExclusiveGroup))
        {
            constraints.Add(new("exactlyOneOf", group.Select(item => item.Name).ToArray()));
        }
        if (descriptor.Id == "trace.range-shaders")
        {
            constraints.Add(new("requires", ["--shader-occurrence"], "--shader-hash"));
        }
        if (descriptor.Id is "inspect-pass" or "compare-ranges")
        {
            constraints.Add(new("requiresValue", ["--table", "--cursor", "--limit"], "--sections", "metrics"));
            constraints.Add(new("requiresValue", ["--top-shaders"], "--sections", "shaders"));
            if (descriptor.Id == "compare-ranges")
            {
                constraints.Add(new("requiresValue", ["--include-unchanged"], "--sections", "metrics"));
            }
        }
        // GPU Trace Viewer operations use the reusable session transport.
        // Capture Offline Replay is intentionally one-shot and must not
        // advertise a session lifetime it does not implement.
        var opensSession = descriptor.OpensViewer &&
            !descriptor.Id.StartsWith("capture.", StringComparison.Ordinal);
        return descriptor with
        {
            Invocation = descriptor.Invocation + " [--workspace <absolute-path>]",
            Parameters = opensSession
                ? [.. parameters, OperationParameters.SessionIdleTimeout, OperationParameters.Workspace]
                : [.. parameters, OperationParameters.Workspace],
            Constraints = constraints.Count == 0 ? null : constraints,
        };
    }
}
