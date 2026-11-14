using NsightAnalyzer.Core;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerMetricCatalogReader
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
            eventOrdinal, eventPath, requireMetricViews: true);
        settings["POLL_INTERVAL_MS"] = "100";
        settings["METRIC_CATALOG_ONLY"] = "1";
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
            var value = BridgeProjection.ProjectRangeMetricCatalog(
                run.Document.RootElement,
                eventOrdinal,
                eventPath,
                cursor,
                limit);
            return OperationResult.Success(
                value,
                [ViewerProbeRunner.CreateProvenance(
                    run, artifact, "trace.range-metric-catalog/v1")],
                ViewerFactSupport.ViewerWarnings);
        }
        catch (BridgeScopeUnsupportedException exception)
        {
            return ViewerFactSupport.ScopeUnsupportedFailure(exception);
        }
        catch (BridgeSchemaException exception)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }
}
