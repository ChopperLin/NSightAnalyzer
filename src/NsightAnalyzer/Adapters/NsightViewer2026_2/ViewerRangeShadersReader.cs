using NsightAnalyzer.Core;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerRangeShadersReader
{
    public static async Task<OperationResult> ReadAsync(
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
        string? stageContains = null)
    {
        var opened = await TraceArtifactReader.OpenAsync(
            tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var settings = BridgeSettings(eventOrdinal, eventPath);

        var probe = await ViewerProbeRunner.RunAsync(
            artifact,
            ViewerProbeMode.SelectionMetricsExport,
            "NsightSolidProbeSelectionMetricsV1",
            settings,
            viewerPath,
            timeoutMs,
            ViewerProbeCachePolicy.RangeShadersV1);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }

        using var run = probe.Run!;
        try
        {
            var value = BridgeProjection.ProjectRangeShaders(
                run.Document.RootElement,
                eventOrdinal,
                eventPath,
                shaderHash,
                shaderOccurrence,
                cursor,
                limit,
                sampledOnly,
                sort,
                stageContains);
            var warnings = value.Shaders.Items.Any(item =>
                item.DependencySampleAvailability == "pending")
                ? [.. ViewerFactSupport.ShaderWarnings, ViewerFactSupport.PendingDependencySamplesWarning]
                : ViewerFactSupport.ShaderWarnings;
            return OperationResult.Success(
                value,
                [
                    ViewerProbeRunner.CreateProvenance(
                        run, artifact, "trace.range-shaders/v1"),
                ],
                warnings);
        }
        catch (BridgeFactNotFoundException exception)
        {
            return OperationResult.Failure(
                ErrorCategory.NotFound,
                exception.Code,
                exception.Message);
        }
        catch (BridgeScopeUnsupportedException exception)
        {
            return ViewerFactSupport.ScopeUnsupportedFailure(exception);
        }
        catch (BridgeSchemaException exception)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
        catch (BridgeFactUnavailableException exception)
        {
            return OperationResult.Failure(ErrorCategory.Unavailable,
                exception.Code, exception.Message, exception.Detail);
        }
    }

    internal static Dictionary<string, string> BridgeSettings(
        int? eventOrdinal,
        string? eventPath)
    {
        var settings = ViewerEventParametersReader.ScopedSettings(
            eventOrdinal, eventPath);
        settings["POLL_INTERVAL_MS"] = "200";
        settings["MODEL_CLASS_MATCH"] =
            "NV::ShaderProfiler::UI::SampleItemTreeModel";
        settings["MODEL_OBJECT_MATCH"] = "SampleItemModel";
        settings["MODEL_MATCH_MODE"] = "exact";
        settings["MODEL_ATTACHED_VIEW_OBJECT_MATCH"] = "SampleTreeView";
        settings["MODEL_COLUMNS"] = "0,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,38";
        settings["MODEL_LIMIT"] = "25000";
        settings["MODEL_SETTLE_MIN_POLLS"] = "16";
        settings["ACTIVATE_PANEL"] = "FlatTabPanel_Shader Pipelines";
        settings["ACTIVATE_PANEL_VIA_BUTTON"] = "1";
        settings["PANEL_SETTLE_MIN_POLLS"] = "6";
        settings["COMBO_OBJECT_MATCH"] = "GroupByComboBox";
        settings["COMBO_MATCH_MODE"] = "exact";
        settings["COMBO_SELECT_MATCH"] = "Pipeline Object";
        settings["COMBO_SELECT_MATCH_MODE"] = "exact";
        settings["COMBO_SELECT_TRIGGER"] = "activated";
        settings["COMBO_SELECT_SETTLE_MIN_POLLS"] = "12";
        return settings;
    }
}
