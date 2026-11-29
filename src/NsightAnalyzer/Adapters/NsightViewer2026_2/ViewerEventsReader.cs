using NsightAnalyzer.Core;
using System.Globalization;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerEventsReader
{
    private static readonly string[] ActionOnlyExcludedPrefixes =
    [
        "ResourceBarrier(",
        "SetDescriptorHeaps(",
        "SetComputeRoot",
        "SetGraphicsRoot",
        "IASet",
        "OMSet",
        "RSSet",
        "SOSet",
        "SetPipelineState(",
        "vkCmdPipelineBarrier",
        "vkCmdBindDescriptorSets",
        "vkCmdPushConstants",
        "vkCmdSet",
    ];

    internal static readonly string ActionOnlyExcludedPrefixesValue =
        string.Join(';', ActionOnlyExcludedPrefixes);

    internal static bool IsActionEvent(string description)
    {
        foreach (var prefix in ActionOnlyExcludedPrefixes)
        {
            if (description.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return true;
    }

    public static async Task<OperationResult> ReadAsync(
        string tracePath,
        string? viewerPath,
        int timeoutMs,
        int cursor,
        int limit,
        int? withinEventOrdinal = null,
        string? nameContains = null,
        bool actionOnly = false,
        int? aroundEventOrdinal = null,
        int before = 5,
        int after = 15)
    {
        var opened = await TraceArtifactReader.OpenAsync(
            tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess)
        {
            return OperationResult.Failure(opened.Error!);
        }
        var artifact = opened.Artifact!;
        var requestCursor = cursor;
        var requestLimit = limit;
        if (aroundEventOrdinal is not null)
        {
            requestCursor = Math.Max(0, aroundEventOrdinal.Value - before);
            var endOrdinal = aroundEventOrdinal.Value + after;
            requestLimit = Math.Clamp(
                checked(endOrdinal - requestCursor + 1),
                1,
                ContractLimits.MaximumPageLimit);
        }

        var settings = new Dictionary<string, string>
        {
            ["EVENT_OFFSET"] = requestCursor.ToString(CultureInfo.InvariantCulture),
            ["EVENT_LIMIT"] = requestLimit.ToString(CultureInfo.InvariantCulture),
            ["EVENT_INCLUDE_ITEM_DATA"] = "0",
            ["MAX_DEPTH"] = "64",
        };
        if (aroundEventOrdinal is null)
        {
            if (withinEventOrdinal is not null)
            {
                settings["EVENT_WITHIN_ORDINAL"] =
                    withinEventOrdinal.Value.ToString(CultureInfo.InvariantCulture);
            }
            if (!string.IsNullOrWhiteSpace(nameContains))
            {
                settings["EVENT_NAME_COLUMN"] = "0";
                settings["EVENT_NAME_CONTAINS"] = nameContains;
            }
            if (actionOnly)
            {
                settings["EVENT_GRAIN_COLUMN"] = "0";
                settings["EVENT_GRAIN_MODE"] = "exclude";
                settings["EVENT_GRAIN_PREFIXES"] = ActionOnlyExcludedPrefixesValue;
            }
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
            var value = BridgeProjection.ProjectEvents(
                run.Document.RootElement,
                requestCursor,
                requestLimit,
                aroundEventOrdinal is null ? withinEventOrdinal : null);
            if (aroundEventOrdinal is not null && (actionOnly || !string.IsNullOrWhiteSpace(nameContains)))
            {
                var filtered = value.Events.Items
                    .Where(item =>
                        (!actionOnly || IsActionEvent(item.Key.Description)) &&
                        (string.IsNullOrWhiteSpace(nameContains) ||
                         item.Key.Description.Contains(nameContains, StringComparison.OrdinalIgnoreCase)))
                    .ToArray();
                value = new(value.Events with
                {
                    Items = filtered,
                    ReturnedCount = filtered.Length,
                });
            }
            return OperationResult.Success(
                value,
                [ViewerProbeRunner.CreateProvenance(run, artifact, "trace.events/v1")],
                ViewerFactSupport.ViewerWarnings);
        }
        catch (BridgeFactNotFoundException exception)
        {
            return OperationResult.Failure(
                ErrorCategory.NotFound,
                exception.Code,
                exception.Message);
        }
        catch (BridgeSchemaException exception)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }
}
