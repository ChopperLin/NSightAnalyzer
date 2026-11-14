using NsightAnalyzer.Core;
using System.Globalization;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerOutlineReader
{
    public static async Task<OperationResult> ReadAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int cursor,
        int limit,
        string grain)
    {
        var opened = await TraceArtifactReader.OpenAsync(
            tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var settings = new Dictionary<string, string>
        {
            ["EVENT_OFFSET"] = cursor.ToString(CultureInfo.InvariantCulture),
            ["EVENT_LIMIT"] = limit.ToString(CultureInfo.InvariantCulture),
            ["EVENT_INCLUDE_ITEM_DATA"] = "0",
            ["MAX_DEPTH"] = "64",
            // The Event List reports column 1 as a single command index for one
            // command and as an inclusive span for a range. Filtering on the
            // separator keeps only span rows, so the bridge returns the range
            // skeleton instead of every draw, barrier and descriptor call.
            ["EVENT_FILTER_COLUMN"] = "1",
            ["EVENT_FILTER_CONTAINS"] = "-",
        };
        // Grain is pushed into the bridge rather than applied after paging.
        // Filtering here would page over rows the caller discards, so a
        // 28,000-range report would still cost every page to read one grain.
        if (grain != EventGrain.All)
        {
            settings["EVENT_NAME_COLUMN"] = "0";
            settings["EVENT_NAME_PREFIXES"] =
                string.Join(';', EventGrain.ContainerPrefixes);
            settings["EVENT_NAME_SUBSTRINGS"] =
                string.Join(';', EventGrain.ContainerSubstrings);
            settings["EVENT_NAME_MODE"] =
                grain == EventGrain.Container ? "include" : "exclude";
        }
        var probe = await ViewerProbeRunner.RunAsync(
            artifact,
            ViewerProbeMode.EventExport,
            "NsightSolidProbeEventListV1",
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
            var value = BridgeProjection.ProjectOutline(
                run.Document.RootElement, cursor, limit, grain);
            return OperationResult.Success(
                value,
                [ViewerProbeRunner.CreateProvenance(run, artifact, "trace.outline/v1")],
                ViewerFactSupport.ViewerWarnings);
        }
        catch (BridgeSchemaException exception)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }
}
