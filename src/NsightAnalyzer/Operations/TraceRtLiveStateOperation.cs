using System.Diagnostics;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Operations;

/// <summary>
/// Reads the Viewer's RT Live State view for one exact range and ray-tracing
/// shader: each TraceRay call site and the values the Viewer reports live
/// across it. The view lists every call site of the range independently of the
/// Shader Pipelines selection, so the shader is resolved against the range
/// inventory and matched by exported function name plus DXIL library hash.
/// </summary>
internal static class TraceRtLiveStateOperation
{
    public static async Task<OperationResult> ExecuteAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int? eventOrdinal,
        string? eventPath,
        string shaderStage,
        string shaderHash,
        int shaderOccurrence,
        int cursor,
        int limit)
    {
        var elapsed = Stopwatch.StartNew();
        var opened = await TraceArtifactReader.OpenAsync(tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var inventoryProbe = await ViewerProbeRunner.RunAsync(
            artifact, ViewerProbeMode.SelectionMetricsExport,
            "NsightSolidProbeSelectionMetricsV1",
            TraceRangeShadersOperation.BridgeSettings(eventOrdinal, eventPath),
            viewerPath, timeoutMs, ViewerProbeCachePolicy.RangeShadersV1);
        if (!inventoryProbe.IsSuccess)
        {
            return OperationResult.Failure(inventoryProbe.Error!);
        }

        ShaderProfileValue shader;
        FactProvenance inventoryProvenance;
        using (var inventoryRun = inventoryProbe.Run!)
        {
            var resolved = Project(() => BridgeProjection.ResolveRtLiveStateShader(
                inventoryRun.Document.RootElement, eventOrdinal, eventPath,
                shaderStage, shaderHash, shaderOccurrence));
            if (resolved.Error is not null)
            {
                return resolved.Error;
            }
            shader = resolved.Value!;
            inventoryProvenance = ViewerProbeRunner.CreateProvenance(
                inventoryRun, artifact, "trace.range-shaders/v1");
        }

        var remainingMs = timeoutMs - (int)Math.Min(int.MaxValue, elapsed.ElapsedMilliseconds);
        if (remainingMs <= 0)
        {
            return OperationResult.Failure(ErrorCategory.Timeout, "trace.rt_live_state_timeout",
                "Resolving the shader exhausted the RT Live State request deadline.");
        }

        var settings = TraceEventParametersOperation.ScopedSettings(eventOrdinal, eventPath);
        settings["MODEL_CLASS_MATCH"] = "NV::ShaderProfiler::UI::TraceRayLiveStateItemTreeModel";
        settings["MODEL_OBJECT_MATCH"] = "TraceRayLiveStateItemTreeModel";
        settings["MODEL_MATCH_MODE"] = "exact";
        // The default-visible columns plus the hidden IL Location (7), which
        // keeps the DXIL library hash once a PDB turns Source Location into HLSL.
        // The other hidden columns are not part of the projection.
        settings["MODEL_COLUMNS"] = "0,1,2,3,4,6,7";
        settings["MODEL_LIMIT"] = "25000";
        settings["MODEL_REQUIRED_MIN_COUNT"] = "1";
        settings["MODEL_SETTLE_MIN_POLLS"] = "12";
        settings["ACTIVATE_PANEL"] = "FlatTabPanel_RT Live State";
        settings["ACTIVATE_PANEL_VIA_BUTTON"] = "1";
        settings["PANEL_SETTLE_MIN_POLLS"] = "6";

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
        var projected = Project(() => BridgeProjection.ProjectRtLiveState(
            run.Document.RootElement, eventOrdinal, eventPath, shader, cursor, limit));
        return projected.Error ?? OperationResult.Success(
            projected.Value!,
            [
                inventoryProvenance,
                ViewerProbeRunner.CreateProvenance(run, artifact, "trace.rt-live-state/v1"),
            ],
            OperationSupport.ShaderWarnings);
    }

    private static (T? Value, OperationResult? Error) Project<T>(Func<T> projection)
        where T : class
    {
        try
        {
            return (projection(), null);
        }
        catch (BridgeScopeUnsupportedException exception)
        {
            return (null, OperationSupport.ScopeUnsupportedFailure(exception));
        }
        catch (BridgeFactNotFoundException exception)
        {
            return (null, OperationResult.Failure(ErrorCategory.NotFound, exception.Code, exception.Message));
        }
        catch (BridgeFactUnavailableException exception)
        {
            return (null, OperationResult.Failure(
                ErrorCategory.Unavailable, exception.Code, exception.Message, exception.Detail));
        }
        catch (BridgeSchemaException exception)
        {
            return (null, OperationSupport.ProjectionFailure(exception));
        }
    }
}
