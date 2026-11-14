using NsightAnalyzer.Core;
using NsightAnalyzer.Contracts;
using System.Text.Json;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerInstructionMixReader
{
    public static async Task<OperationResult> ReadAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        int cursor,
        int limit)
    {
        var opened = await TraceArtifactReader.OpenAsync(
            tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var settings = ViewerEventParametersReader.ScopedSettings(
            eventOrdinal, eventPath);
        settings["MODEL_CLASS_MATCH"] =
            "NV::ShaderProfiler::UI::InstructionMixModel";
        settings["MODEL_MATCH_MODE"] = "exact";
        settings["MODEL_COLUMNS"] = "0,1,2,3,4";
        settings["MODEL_LIMIT"] = "1000";
        settings["MODEL_SETTLE_MIN_POLLS"] = "16";
        settings["MODEL_REQUIRED_MIN_COUNT"] = "1";
        settings["ACTIVATE_PANEL"] = "FlatTabPanel_Instruction Mix";
        settings["ACTIVATE_PANEL_VIA_BUTTON"] = "1";
        settings["PANEL_SETTLE_MIN_POLLS"] = "6";
        // Restore whole-range context before refreshing; source requests leave
        // a selected shader behind even when the EventKey changes.
        settings["RANGE_INSTRUCTION_MIX_INITIALIZE"] = "1";
        settings["INVOKE_CLASS_MATCH"] = "NV::ShaderProfiler::UI::SummaryPage";
        settings["INVOKE_MATCH_MODE"] = "exact";
        settings["INVOKE_METHOD"] = "SelectionChanged";
        settings["INVOKE_SETTLE_MIN_POLLS"] = "16";

        var probe = await ViewerProbeRunner.RunAsync(
            artifact,
            ViewerProbeMode.SelectionMetricsExport,
            "NsightSolidProbeSelectionMetricsV1",
            settings,
            viewerPath,
            timeoutMs);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }

        using var run = probe.Run!;
        try
        {
            VerifyInitialization(run.Document.RootElement);
            var value = BridgeProjection.ProjectRangeInstructionMix(
                run.Document.RootElement,
                eventOrdinal,
                eventPath,
                cursor,
                limit);
            return OperationResult.Success(
                value,
                [
                    ViewerProbeRunner.CreateProvenance(
                        run, artifact, "trace.range-instruction-mix/v1"),
                ],
                ViewerFactSupport.ShaderWarnings);
        }
        catch (BridgeScopeUnsupportedException exception)
        {
            return ViewerFactSupport.ScopeUnsupportedFailure(exception);
        }
        catch (BridgeFactUnavailableException exception)
        {
            return OperationResult.Failure(
                ErrorCategory.Unavailable,
                exception.Code,
                exception.Message,
                exception.Detail);
        }
        catch (BridgeSchemaException exception)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }

    internal static void VerifyInitialization(JsonElement root)
    {
        static bool True(JsonElement value, string name) =>
            value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.True;
        static bool Text(JsonElement value, string name, string expected) =>
            value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String &&
            property.GetString() == expected;
        static bool One(JsonElement value, string name) =>
            value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt32(out var count) && count == 1;
        if (!True(root, "rangeInstructionInitialized") ||
            !True(root, "rangeInstructionTimelineMatches") ||
            !True(root, "rangeInstructionSelectionCleared") ||
            !One(root, "rangeInstructionSummaryCount") ||
            !True(root, "invokeScheduled") || !True(root, "invokeStarted") ||
            !True(root, "invokeCompleted") || !True(root, "invokeSucceeded") ||
            !Text(root, "invokeMethod", "SelectionChanged") ||
            !Text(root, "invokeMethodSignature", "SelectionChanged()") ||
            !One(root, "invokeTargetCandidateCount") ||
            !root.TryGetProperty("invokeTarget", out var target) || target.ValueKind != JsonValueKind.Object ||
            !Text(target, "class", "NV::ShaderProfiler::UI::SummaryPage"))
        {
            throw new BridgeSchemaException(
                "The range Instruction Mix context was not cleared and refreshed on one verified summary provider.");
        }
    }
}
