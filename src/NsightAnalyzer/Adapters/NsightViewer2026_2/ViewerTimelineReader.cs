using System.Globalization;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerTimelineReader
{
    private const string Schema = "NsightSolidProbeTimelineV1";
    public static Task<OperationResult> ReadMetricsAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ReadAsync(trace, viewer, timeout, "metrics", null, cursor, limit, ViewerProbeMode.TimelineMetrics);
    public static Task<OperationResult> ReadSamplesAsync(string trace, string? viewer, int timeout, string key, int cursor, int limit) =>
        ReadAsync(trace, viewer, timeout, "samples", key, cursor, limit, ViewerProbeMode.TimelineSamples);
    public static Task<OperationResult> ReadContextsAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ReadAsync(trace, viewer, timeout, "contexts", null, cursor, limit, ViewerProbeMode.TimelineContexts);
    public static Task<OperationResult> ReadSynchronizationAsync(string trace, string? viewer, int timeout, int cursor, int limit) =>
        ReadAsync(trace, viewer, timeout, "sync", null, cursor, limit, ViewerProbeMode.TimelineSynchronization);

    private static async Task<OperationResult> ReadAsync(string path, string? viewer, int timeout,
        string query, string? key, int cursor, int limit, ViewerProbeMode mode)
    {
        var opened = await TraceArtifactReader.OpenAsync(path, "localWeak", timeout);
        if (!opened.IsSuccess) return OperationResult.Failure(opened.Error!);
        var artifact = opened.Artifact!;
        var settings = new Dictionary<string, string>
        {
            ["TIMELINE_CURSOR"] = cursor.ToString(CultureInfo.InvariantCulture),
            ["TIMELINE_LIMIT"] = limit.ToString(CultureInfo.InvariantCulture),
        };
        if (key is not null) settings["TIMELINE_METRIC_KEY"] = key;
        var probe = await ViewerProbeRunner.RunAsync(artifact, mode, Schema, settings, viewer, timeout);
        if (!probe.IsSuccess) return OperationResult.Failure(probe.Error!);
        using var run = probe.Run!;
        try
        {
            var root = run.Document.RootElement;
            Require(root.GetProperty("timelineStable").GetBoolean() &&
                Int(root, "stableTimelineSamples") >= 3, "Timeline did not reach a stable decoded snapshot.");
            var body = root.GetProperty("timeline");
            if (Text(body, "status") != "complete")
            {
                var code = Text(body, "code");
                var category = code == "metric-not-found" ? ErrorCategory.NotFound :
                    code == "unsupported-ui-module" ? ErrorCategory.AdapterMismatch : ErrorCategory.Unavailable;
                return OperationResult.Failure(category, "trace.timeline_unavailable",
                    "The requested decoded Timeline facts are unavailable.", code);
            }
            var value = Project(body, artifact.ToContract(), query, key, cursor, limit,
                root.GetProperty("applicationVersion").GetString()!);
            if (value is TimelineSamplesValue samples && samples.Metric.Availability == "unavailable")
                return OperationResult.Failure(ErrorCategory.Unavailable, "trace.timeline_metric_unavailable",
                    "The selected Timeline metric has no decoded sampling data in this report.");
            var provenance = ViewerProbeRunner.CreateProvenance(run, artifact, "trace.timeline/" + query + "/v1")
                with { Source = "NsightGraphicsViewerDecodedTimeline" };
            return OperationResult.Success(value, [provenance], ViewerFactSupport.ViewerWarnings);
        }
        catch (Exception exception) when (exception is BridgeSchemaException or KeyNotFoundException or
            InvalidOperationException or FormatException or OverflowException)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }

    internal static object Project(JsonElement body, TraceArtifactInfo trace, string query,
        string? key, int cursor, int limit, string decoder)
    {
        Require(Text(body, "schema") == "NsightDecodedTimelineV1" && Text(body, "status") == "complete" &&
            Text(body, "scope") == "wholeTrace" && Text(body, "query") == query, "Timeline request/scope mismatch.");
        var expectedHash = decoder switch
        {
            "2026.3.1.0 (build 38722833) (public-release)" => "79c8abbefc3c98026d5d49b2f0348adaa66cfd07df7b5be60047963dda24ece4",
            "2026.2.0.0 (build 37991608) (public-release)" => "b4440c29315e92f4a0afa13ceb3505d4d7009e70b3fc9703b7e6b10396d1c422",
            _ => throw new BridgeSchemaException("Timeline decoder is not an exact admitted build."),
        };
        Require(Text(body, "uiModuleSha256") == expectedHash, "Timeline UI module identity mismatch.");
        var sourceClock = body.GetProperty("clock");
        var clock = new TimelineClock(Text(sourceClock, "unit"), Text(sourceClock, "originTimestamp"),
            Text(sourceClock, "endTimestamp"), Long(sourceClock, "duration"), sourceClock.GetProperty("displayClipsEnd").GetBoolean());
        var origin = Timestamp(clock.OriginTimestampNs);
        var end = Timestamp(clock.EndTimestampNs);
        Require(clock.Unit == "ns" && end > origin && end - origin == clock.DurationNs &&
            clock.DurationNs <= 3_600_000_000_000L && clock.DisplayClipsEnd == decoder.StartsWith("2026.3.1.0", StringComparison.Ordinal),
            "Timeline clock domain is inconsistent.");
        var page = body.GetProperty("page");
        var keyScope = "t" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            expectedHash + "|" + clock.OriginTimestampNs + "|" + clock.EndTimestampNs)))[..16];
        return query switch
        {
            "metrics" => new TimelineMetricsValue(trace, "wholeTrace", clock,
                ProjectPage(page, cursor, limit, 100000, item => Metric(item, keyScope))),
            "samples" => SamplesValue(body, trace, clock, key!, keyScope, cursor, limit),
            "contexts" => new ContextIntervalsValue(trace, "wholeTrace", clock,
                ProjectPage(page, cursor, limit, 200000, item => Context(item, clock))),
            "sync" => new QueueSyncEventsValue(trace, "wholeTrace", clock,
                ProjectPage(page, cursor, limit, 100000, item => Synchronization(item, clock))),
            _ => throw new BridgeSchemaException("Unknown Timeline fact family."),
        };
    }

    private static TimelineSamplesValue SamplesValue(JsonElement body, TraceArtifactInfo trace,
        TimelineClock clock, string key, string keyScope, int cursor, int limit)
    {
        var metric = Metric(body.GetProperty("metric"), keyScope);
        Require(metric.Key == key, "Timeline sample metric identity changed.");
        var samples = ProjectPage(body.GetProperty("page"), cursor, limit, 2000000, item => Sample(item, clock));
        Require(metric.Availability == "unavailable" || samples.TotalCount == metric.SampleCount,
            "Timeline metric/sample counts disagree.");
        Require(samples.Items.Zip(samples.Items.Skip(1)).All(pair =>
            Timestamp(pair.First.TimestampNs) < Timestamp(pair.Second.TimestampNs)), "Sampling timestamps are not ordered.");
        return new(trace, "wholeTrace", clock, metric, samples);
    }

    private static Page<T> ProjectPage<T>(JsonElement page, int cursor, int limit, int maximum, Func<JsonElement, T> project)
    {
        var total = Int(page, "total");
        var array = page.GetProperty("items");
        Require(cursor >= 0 && limit is > 0 and <= 10000 && Int(page, "offset") == cursor && Int(page, "limit") == limit &&
            total >= 0 && total <= maximum && array.ValueKind == JsonValueKind.Array &&
            array.GetArrayLength() == Int(page, "returned") && array.GetArrayLength() == Math.Min(limit, Math.Max(0, total - cursor)),
            "Timeline page is incomplete or belongs to a different request.");
        var more = (long)cursor + array.GetArrayLength() < total;
        var next = page.GetProperty("nextCursor");
        Require(page.GetProperty("truncated").GetBoolean() == more &&
            (more ? next.ValueKind == JsonValueKind.Number && next.GetInt32() == cursor + array.GetArrayLength() : next.ValueKind == JsonValueKind.Null),
            "Timeline pagination does not close.");
        var result = new List<T>();
        foreach (var item in array.EnumerateArray())
        {
            Require(Int(item, "sourceOrdinal") == cursor + result.Count, "Timeline source order is not stable.");
            result.Add(project(item));
        }
        return new(result, cursor, limit, total, result.Count, more, more ? cursor + result.Count : null);
    }

    private static TimelineMetricFact Metric(JsonElement item, string keyScope)
    {
        var row = Int(item, "rowOrdinal");
        var series = Int(item, "seriesOrdinal");
        var key = Text(item, "key");
        var availability = Text(item, "availability");
        var count = Int(item, "sampleCount");
        Require(row is >= 0 and < 4096 && series is >= 0 and < 4096 && key == $"{keyScope}:r{row}:s{series}" &&
            availability is "available" or "empty" or "unavailable" && count is >= 0 and <= 2000000 &&
            (availability != "empty" || count == 0), "Timeline metric identity/availability is invalid.");
        return new(key, Int(item, "sourceOrdinal"), row, series, Text(item, "rowLabel"), Text(item, "displayName"),
            Text(item, "metricSuffix"), Text(item, "unit"), availability, count);
    }

    private static TimelineSampleFact Sample(JsonElement item, TimelineClock clock)
    {
        var timestamp = Text(item, "timestampNs");
        var source = Timestamp(timestamp);
        var origin = Timestamp(clock.OriginTimestampNs);
        var end = Timestamp(clock.EndTimestampNs);
        var relative = Long(item, "relativeTimeNs");
        var display = Long(item, "displayTimeNs");
        var clipped = item.GetProperty("clipped").GetBoolean();
        var valueElement = item.GetProperty("value");
        double? value = valueElement.ValueKind == JsonValueKind.Null ? null : valueElement.GetDouble();
        var availability = Text(item, "availability");
        var displayValid = item.GetProperty("displayValid").GetBoolean();
        Require(relative == source - origin && display == (clock.DisplayClipsEnd ? Math.Clamp(source, origin, end) : Math.Max(source, origin)) - origin &&
            clipped == (source < origin || (clock.DisplayClipsEnd && source > end)) && (value is null || double.IsFinite(value.Value)) &&
            availability == (displayValid ? "available" : "unavailable") && (!displayValid || value is >= 0),
            "Timeline sample time/value semantics do not close.");
        return new(Int(item, "sourceOrdinal"), timestamp, relative, display, clipped, value, availability, displayValid);
    }

    private static ContextIntervalFact Context(JsonElement item, TimelineClock clock)
    {
        var ordinal = Int(item, "sourceOrdinal");
        var start = Long(item, "startNs");
        var end = Long(item, "endNs");
        Require(Text(item, "key") == $"context-interval/{ordinal}" && start >= 0 && end >= start &&
            end <= clock.DurationNs + (clock.DisplayClipsEnd ? 0 : 3_600_000_000_000L) &&
            Long(item, "durationNs") == end - start && Text(item, "contextIdentityAvailability") == "unknown" &&
            Text(item, "collectionOrigin") == "viewerDecoded", "Context interval identity or time is invalid.");
        return new(Text(item, "key"), ordinal, Text(item, "label"), start, end, end - start,
            item.GetProperty("isCapturedContext").GetBoolean(), "unknown", "viewerDecoded", end > clock.DurationNs);
    }

    private static QueueSyncEventFact Synchronization(JsonElement item, TimelineClock clock)
    {
        var ordinal = Int(item, "sourceOrdinal");
        var key = Text(item, "key");
        var kind = Text(item, "kind");
        var queue = Int(item, "queueIndex");
        var sourceStart = item.GetProperty("startTimestampNs").ValueKind == JsonValueKind.Null ? null : Text(item, "startTimestampNs");
        var sourceEnd = Text(item, "endTimestampNs");
        long? start = item.GetProperty("startNs").ValueKind == JsonValueKind.Null ? null : Long(item, "startNs");
        var end = Long(item, "endNs");
        var origin = Timestamp(clock.OriginTimestampNs);
        var intersects = item.GetProperty("intersectsCapture").GetBoolean();
        Require(key == $"sync-event/{ordinal}" && kind is "wait" or "signal" && queue >= 0 &&
            (sourceStart is null ? start is null : start == Timestamp(sourceStart) - origin) &&
            end == Timestamp(sourceEnd) - origin && (start is null || end >= start) &&
            Text(item, "startAvailability") == (start is null ? "unknown" : "available") &&
            intersects == (end >= 0 && (start is null || start <= clock.DurationNs)) &&
            Text(item, "timeSemantics") == "viewerDecodedInterval", "Synchronization identity or time is invalid.");
        var objects = new List<SyncObjectFact>();
        foreach (var source in item.GetProperty("objects").EnumerateArray())
        {
            Require(objects.Count < 128 && Int(source, "sourceOrdinal") == objects.Count &&
                Text(source, "key").StartsWith("sync-object/", StringComparison.Ordinal) && Int(source, "typeCode") >= 0 &&
                ulong.TryParse(Text(source, "value"), NumberStyles.None, CultureInfo.InvariantCulture, out _),
                "Synchronization object identity is invalid.");
            objects.Add(new(objects.Count, Text(source, "key"), Int(source, "typeCode"), Text(source, "typeName"), Text(source, "value")));
        }
        return new(key, ordinal, kind, queue, Text(item, "label"), objects, sourceStart, sourceEnd, start, end, intersects,
            "viewerDecodedInterval", start is null ? "unknown" : "available");
    }

    private static int Int(JsonElement value, string key) => value.GetProperty(key).GetInt32();
    private static long Long(JsonElement value, string key) => value.GetProperty(key).GetInt64();
    private static string Text(JsonElement value, string key)
    {
        var text = value.GetProperty(key).GetString();
        Require(text is not null && text.Length <= 16384, "Timeline text is absent or oversized.");
        return text!;
    }
    private static long Timestamp(string text)
    {
        Require(long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value), "Timeline timestamp is not an exact integer.");
        return value;
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new BridgeSchemaException(message);
    }
}
