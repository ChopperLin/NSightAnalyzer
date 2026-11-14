using NsightAnalyzer.Core;
using System.Globalization;
using System.Diagnostics;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerShaderSourceReader
{
    public static async Task<OperationResult> ReadAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        string shaderStage,
        string shaderHash,
        int shaderOccurrence,
        int cursor,
        int limit,
        int? sourceLine = null)
    {
        var elapsed = Stopwatch.StartNew();
        var opened = await TraceArtifactReader.OpenAsync(
            tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var inventoryProbe = await ViewerProbeRunner.RunAsync(
            artifact, ViewerProbeMode.SelectionMetricsExport,
            "NsightSolidProbeSelectionMetricsV1",
            ViewerRangeShadersReader.BridgeSettings(eventOrdinal, eventPath),
            viewerPath, timeoutMs, ViewerProbeCachePolicy.RangeShadersV1);
        if (!inventoryProbe.IsSuccess)
        {
            return OperationResult.Failure(inventoryProbe.Error!);
        }
        ShaderSourceSelection selection;
        FactProvenance inventoryProvenance;
        using (var inventoryRun = inventoryProbe.Run!)
        {
            try
            {
                selection = BridgeProjection.ResolveShaderSourceSelection(
                    inventoryRun.Document.RootElement, eventOrdinal, eventPath,
                    shaderStage, shaderHash, shaderOccurrence);
                inventoryProvenance = ViewerProbeRunner.CreateProvenance(
                    inventoryRun, artifact, "trace.range-shaders/v1");
            }
            catch (BridgeScopeUnsupportedException exception)
            {
                return ViewerFactSupport.ScopeUnsupportedFailure(exception);
            }
            catch (BridgeFactNotFoundException exception)
            {
                return OperationResult.Failure(ErrorCategory.NotFound, exception.Code, exception.Message);
            }
            catch (BridgeFactUnavailableException exception)
            {
                return OperationResult.Failure(ErrorCategory.Unavailable, exception.Code, exception.Message, exception.Detail);
            }
            catch (BridgeSchemaException exception)
            {
                return ViewerFactSupport.ProjectionFailure(exception);
            }
        }
        var remainingMs = timeoutMs - (int)Math.Min(int.MaxValue, elapsed.ElapsedMilliseconds);
        if (remainingMs <= 0)
        {
            return OperationResult.Failure(ErrorCategory.Timeout, "trace.shader_source_timeout",
                "Resolving the shader exhausted the source request deadline.");
        }
        var settings = ViewerEventParametersReader.ScopedSettings(
            eventOrdinal, eventPath);
        settings["MODEL_CLASS_MATCH"] =
            "NV::SourceCorrelation::SourceModel";
        settings["MODEL_MATCH_MODE"] = "exact";
        // The Source panel keeps the providers of previously opened shaders.
        // Export only the provider its source tables are attached to; shaders of
        // one ray-tracing library otherwise share the hash with stale providers.
        settings["MODEL_SHARE_PARENT_WITH_VISIBLE_VIEW_CLASS_MATCH"] = "NV::UI::TableView";
        settings["MODEL_SHARE_PARENT_ANY_VISIBILITY"] = "1";
        settings["MODEL_COLUMNS"] = "0,2,3,4,5,6,7,25,26,27,28,29,30,31";
        settings["MODEL_LIMIT"] = "25000";
        settings["MODEL_SETTLE_MIN_POLLS"] = "12";
        settings["MODEL_SELECT_VIEW_OBJECT"] = "SampleTreeView";
        settings["MODEL_SELECT_MATCH"] = shaderHash;
        settings["MODEL_SELECT_COLUMN"] = "3";
        settings["MODEL_SELECT_MATCH_MODE"] = "exact";
        settings["MODEL_SELECT_OCCURRENCE"] =
            selection.SelectorOccurrence.ToString(CultureInfo.InvariantCulture);
        settings["MODEL_SELECT_REQUIRE_CELLS"] =
            BridgeProjection.ShaderSourceRequiredCells(selection);
        settings["MODEL_SELECT_PREPARE_PANEL"] =
            "FlatTabPanel_Shader Pipelines";
        settings["MODEL_SELECT_PREPARE_PANEL_SETTLE_MIN_POLLS"] = "4";
        settings["MODEL_SELECT_SETTLE_MIN_POLLS"] = "6";
        settings["MODEL_SELECT_PROVIDER_STABLE_MIN_POLLS"] = "2";
        settings["MODEL_SELECT_DEFER_PROVIDER_VERIFY_UNTIL_COMBO"] = "1";
        settings["ACTIVATE_PANEL"] = "FlatTabPanel_Shader Source";
        settings["ACTIVATE_PANEL_VIA_BUTTON"] = "1";
        settings["PANEL_SETTLE_MIN_POLLS"] = "6";
        settings["COMBO_ANCESTRY_CLASS_MATCH"] =
            "NV::ShaderProfiler::UI::SourceDetails";
        settings["COMBO_MATCH_MODE"] = "exact";
        settings["COMBO_SELECT_FROM_MODEL_SELECTION"] = "shader-source";
        settings["COMBO_SELECT_MATCH_MODE"] = "exact";
        settings["COMBO_SELECT_OCCURRENCE"] =
            selection.ComboOccurrence.ToString(CultureInfo.InvariantCulture);
        settings["COMBO_SELECT_TRIGGER"] = "activated";
        settings["COMBO_SELECT_SETTLE_MIN_POLLS"] = "12";
        if (sourceLine is not null)
        {
            settings["DXIL_LINE"] = sourceLine.Value.ToString(CultureInfo.InvariantCulture);
            settings["MODEL_CLASS_MATCH"] = "QSortFilterProxyModel;QIdentityProxyModel;NV::SourceCorrelation::SourceModel";
            settings["MODEL_ATTACHED_VIEW_OBJECT_MATCH"] =
                "SelfInstructionMixTable;InputDependenciesTable;OutputStallLocationsTable;SelfInstructionMixSummary;InputDependenciesSummary;OutputStallLocationsSummary;.DXIL.MainTableView";
            settings["MODEL_COLUMNS"] = "0,1,2,3,4";
            settings["METRIC_SETTLE_MAX_POLLS"] = "120";
            settings.Remove("MODEL_SHARE_PARENT_WITH_VISIBLE_VIEW_CLASS_MATCH");
            settings.Remove("MODEL_SHARE_PARENT_ANY_VISIBILITY");
        }

        var probe = await ViewerProbeRunner.RunAsync(
            artifact,
            ViewerProbeMode.SelectionMetricsExport,
            "NsightSolidProbeSelectionMetricsV1",
            settings,
            viewerPath,
            remainingMs);
        if (!probe.IsSuccess)
        {
            return OperationResult.Failure(probe.Error!);
        }

        using var run = probe.Run!;
        try
        {
            object value = sourceLine is not null
                ? BridgeProjection.ProjectSourceRelations(run.Document.RootElement, eventOrdinal, eventPath,
                    selection, sourceLine.Value, cursor, limit)
                : BridgeProjection.ProjectShaderSource(
                run.Document.RootElement,
                eventOrdinal,
                eventPath,
                selection,
                cursor,
                limit);
            return OperationResult.Success(
                value,
                [
                    inventoryProvenance,
                    ViewerProbeRunner.CreateProvenance(
                        run, artifact, sourceLine is null ? "trace.shader-source/v2" : "trace.shader-source-relations/v1"),
                ],
                ViewerFactSupport.ShaderWarnings);
        }
        catch (BridgeScopeUnsupportedException exception)
        {
            return ViewerFactSupport.ScopeUnsupportedFailure(exception);
        }
        catch (BridgeFactNotFoundException exception)
        {
            return OperationResult.Failure(
                ErrorCategory.NotFound,
                exception.Code,
                exception.Message);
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
}
