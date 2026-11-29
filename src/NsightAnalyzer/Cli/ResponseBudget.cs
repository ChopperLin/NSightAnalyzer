using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Cli;

/// <summary>
/// Keeps variable-width pageable responses inside the stdout transport bound.
/// This is a transport projection only: it retains a stable prefix of the
/// already-proven facts and advances nextCursor to the first omitted item.
/// </summary>
internal static class ResponseBudget
{
    internal const string PageReducedWarningCode =
        "runtime.response_page_reduced";

    public static OperationResult Fit(
        string operation,
        OperationResult result,
        bool detail,
        bool compact)
    {
        var timelineCount = result.Value switch
        {
            TimelineMetricsValue timeline => timeline.Metrics.Items.Count,
            TimelineSamplesValue timeline => timeline.Samples.Items.Count,
            ContextIntervalsValue timeline => timeline.Intervals.Items.Count,
            QueueSyncEventsValue timeline => timeline.Events.Items.Count,
            QueueWaitMatchesValue timeline => timeline.Waits.Items.Count,
            CaptureEventsValue capture => capture.Events.Items.Count,
            CaptureObjectsValue capture => capture.Objects.Items.Count,
            CaptureEventOutlineValue capture => capture.Events.Items.Count,
            CaptureEventTablesValue capture => capture.Rows.Items.Count,
            CaptureObjectDetailsValue capture => capture.Usages.Items.Count,
            TraceEventsValue events => events.Events.Items.Count,
            FindEventsValue events => events.Events.Items.Count,
            _ => 0,
        };
        if (result.IsSuccess && timelineCount > 0 && !Fits(operation, result, detail, compact))
        {
            var lower = 1;
            var upper = timelineCount - 1;
            OperationResult? fitted = null;
            while (lower <= upper)
            {
                var count = lower + (upper - lower) / 2;
                var candidate = ResizeTimeline(result, count);
                if (Fits(operation, candidate, detail, compact)) { fitted = candidate; lower = count + 1; }
                else upper = count - 1;
            }
            return fitted ?? result;
        }
        if (!result.IsSuccess ||
            operation != "trace.range-shaders" ||
            result.Value is not RangeShadersValue value ||
            value.Shaders.Items.Count == 0 ||
            Fits(operation, result, detail, compact))
        {
            return result;
        }

        // Row width depends on names, correlation metadata and, in detailed
        // output, instruction mix. Find the largest stable prefix that fits
        // the actual serialized envelope instead of relying on a fixture-sized
        // row estimate. The original page is known not to fit.
        var low = 1;
        var high = value.Shaders.Items.Count - 1;
        OperationResult? best = null;
        while (low <= high)
        {
            var count = low + ((high - low) / 2);
            var candidate = Resize(result, value, count);
            if (Fits(operation, candidate, detail, compact))
            {
                best = candidate;
                low = count + 1;
            }
            else
            {
                high = count - 1;
            }
        }

        // A single pathological row can still exceed the response bound. In
        // that case retain the original result so JsonRenderer emits the
        // existing explicit failure instead of returning an empty/infinite page.
        return best ?? result;
    }

    private static OperationResult ResizeTimeline(OperationResult result, int count)
    {
        object value = result.Value switch
        {
            TimelineMetricsValue timeline => timeline with { Metrics = Prefix(timeline.Metrics, count) },
            TimelineSamplesValue timeline => timeline with { Samples = Prefix(timeline.Samples, count) },
            ContextIntervalsValue timeline => timeline with { Intervals = Prefix(timeline.Intervals, count) },
            QueueSyncEventsValue timeline => timeline with { Events = Prefix(timeline.Events, count) },
            QueueWaitMatchesValue timeline => timeline with { Waits = Prefix(timeline.Waits, count) },
            CaptureEventsValue capture => capture with { Events = Prefix(capture.Events, count) },
            CaptureObjectsValue capture => capture with { Objects = Prefix(capture.Objects, count) },
            CaptureEventOutlineValue capture => capture with { Events = Prefix(capture.Events, count) },
            CaptureEventTablesValue capture => capture with { Rows = Prefix(capture.Rows, count) },
            CaptureObjectDetailsValue capture => capture with { Usages = Prefix(capture.Usages, count) },
            TraceEventsValue events => events with { Events = Prefix(events.Events, count) },
            FindEventsValue events => events with { Events = Prefix(events.Events, count) },
            _ => throw new InvalidOperationException("No Timeline page was supplied."),
        };
        return result with { Value = value, Warnings = (result.Warnings ?? []).Where(w => w.Code != PageReducedWarningCode)
            .Append(new OperationWarning(PageReducedWarningCode,
                "The page was shortened to fit the JSON byte limit. Continue with nextCursor using the same artifact, scope and filters.")).ToArray() };
    }

    private static Page<T> Prefix<T>(Page<T> page, int count)
    {
        var items = page.Items.Take(count).ToArray();
        var next = checked(page.Cursor + items.Length);
        return page with { Items = items, ReturnedCount = items.Length, Truncated = next < page.TotalCount,
            NextCursor = next < page.TotalCount ? next : null };
    }

    private static OperationResult Resize(
        OperationResult result,
        RangeShadersValue value,
        int count)
    {
        var page = value.Shaders;
        var items = page.Items.Take(count).ToArray();
        var nextCursor = checked(page.Cursor + items.Length);
        int? next = nextCursor < page.TotalCount ? nextCursor : null;
        var resized = page with
        {
            Items = items,
            ReturnedCount = items.Length,
            Truncated = next is not null,
            NextCursor = next,
        };
        var warning = new OperationWarning(
            PageReducedWarningCode,
            $"The shader page was safely shortened from {page.ReturnedCount} to {items.Length} rows " +
            $"to keep the JSON response within {ContractLimits.MaximumResponseBytes} bytes. " +
            $"Reissue with the same trace, scope, filters and detail options, setting --cursor " +
            $"{next!.Value}; follow each nextCursor until it is absent. The trace and returned " +
            "shader facts were not modified.");
        var warnings = (result.Warnings ?? [])
            .Where(item => item.Code != PageReducedWarningCode)
            .Append(warning)
            .ToArray();
        return result with
        {
            Value = value with { Shaders = resized },
            Warnings = warnings,
        };
    }

    private static bool Fits(
        string operation,
        OperationResult result,
        bool detail,
        bool compact)
    {
        var projected = AgentResponseProjection.Apply(result, detail);
        return JsonRenderer.Render(
            new(operation, SchemaVersion.V2, projected), compact).WithinBound;
    }
}
