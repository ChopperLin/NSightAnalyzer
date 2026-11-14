using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Wrappers;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class TimelineTests
{
    private const string Multi = "timeline-multiframe-2026.3.json";
    private const string SingleOld = "timeline-single-2026.2.json";
    private const string MultiOld = "timeline-multiframe-2026.2.json";
    private static readonly TraceArtifactInfo Trace = new("fixture.ngfx-gputrace", 654060112,
        DateTime.UnixEpoch, "sha256", "fixture", "fixture");

    [Theory]
    [InlineData(Multi, 2672, 69349, 87, 340)]
    [InlineData(SingleOld, 844, 2408, 1, 26)]
    [InlineData("timeline-single-2026.3.json", 2062, 2408, 1, 26)]
    [InlineData(MultiOld, 844, 69349, 93, 340)]
    public void SemanticPagesRetainRealCountsAndDuplicateMetricLabels(string fixture,
        int metrics, int samples, int contexts, int synchronization)
    {
        var catalog = Read<TimelineMetricsValue>(fixture, "metrics");
        Assert.Equal(metrics, catalog.Metrics.TotalCount);
        Assert.Equal(64, catalog.Metrics.ReturnedCount);
        Assert.True(catalog.Metrics.Truncated);
        Assert.Equal(catalog.Metrics.ReturnedCount, catalog.Metrics.NextCursor);
        Assert.Equal(catalog.Metrics.Items.Count, catalog.Metrics.Items.Select(item => item.Key).Distinct().Count());
        Assert.True(catalog.Metrics.Items.Select(item => item.RowLabel).Distinct().Count() < catalog.Metrics.Items.Count);
        var head = Read<TimelineSamplesValue>(fixture, "samplesHead");
        var tail = Read<TimelineSamplesValue>(fixture, "samplesTail");
        Assert.Equal(samples, head.Samples.TotalCount);
        Assert.Equal(samples - 3, tail.Samples.Cursor);
        Assert.Equal(3, tail.Samples.ReturnedCount);
        Assert.Null(tail.Samples.NextCursor);
        Assert.False(tail.Samples.Truncated);
        Assert.Equal(head.Metric, tail.Metric);
        Assert.Equal(contexts, Read<ContextIntervalsValue>(fixture, "contexts").Intervals.TotalCount);
        Assert.Equal(synchronization, Read<QueueSyncEventsValue>(fixture, "sync").Events.TotalCount);
    }

    [Fact]
    public void OldHostKeepsSamplesAndContextPastCaptureEnd()
    {
        var tail = Read<TimelineSamplesValue>(SingleOld, "samplesTail");
        var last = tail.Samples.Items.Last();
        Assert.Equal(3296, last.RelativeTimeNs - tail.Clock.DurationNs);
        Assert.Equal(last.RelativeTimeNs, last.DisplayTimeNs);
        Assert.False(last.Clipped);
        var context = Assert.Single(Read<ContextIntervalsValue>(SingleOld, "contexts").Intervals.Items);
        Assert.Equal(42459392, context.EndNs);
        Assert.True(context.ExtendsBeyondCapture);
        Assert.Equal("unknown", context.ContextIdentityAvailability);
    }

    [Fact]
    public void NewHostPreservesOriginalSampleTimestampAlongsideClippedDisplayTime()
    {
        var tail = Read<TimelineSamplesValue>("timeline-single-2026.3.json", "samplesTail");
        var last = tail.Samples.Items.Last();
        Assert.Equal(3296, last.RelativeTimeNs - tail.Clock.DurationNs);
        Assert.Equal(tail.Clock.DurationNs, last.DisplayTimeNs);
        Assert.True(last.Clipped);
    }

    [Fact]
    public void ContextRowsPreserveTargetAndOtherProcessesWithoutInventingIds()
    {
        var value = Read<ContextIntervalsValue>(Multi, "contexts");
        Assert.Equal(65, value.Intervals.Items.Count(item => item.IsCapturedContext));
        Assert.Equal(22, value.Intervals.Items.Count(item => !item.IsCapturedContext));
        Assert.All(value.Intervals.Items, item =>
        {
            Assert.Equal("unknown", item.ContextIdentityAvailability);
            Assert.Equal(item.EndNs - item.StartNs, item.DurationNs);
        });
    }

    [Fact]
    public void BothHostsAgreeOnRawSamplesAndSyncWhilePreservingContextBoundaryDifference()
    {
        var oldSamples = Read<TimelineSamplesValue>(MultiOld, "samplesHead");
        var newSamples = Read<TimelineSamplesValue>(Multi, "samplesHead");
        Assert.Equal(oldSamples.Samples.Items, newSamples.Samples.Items);
        var oldSync = Read<QueueSyncEventsValue>(MultiOld, "sync");
        var newSync = Read<QueueSyncEventsValue>(Multi, "sync");
        Assert.Equal(JsonSerializer.Serialize(oldSync.Events), JsonSerializer.Serialize(newSync.Events));
        var oldContexts = Read<ContextIntervalsValue>(MultiOld, "contexts");
        var newContexts = Read<ContextIntervalsValue>(Multi, "contexts");
        Assert.Equal(7, oldContexts.Intervals.Items.Count(item => item.ExtendsBeyondCapture));
        Assert.Equal(oldContexts.Intervals.Items.Take(86), newContexts.Intervals.Items.Take(86));
        Assert.Equal(newContexts.Clock.DurationNs, newContexts.Intervals.Items.Last().EndNs);
    }

    [Fact]
    public void FullSynchronizationIncludesCaptureBoundaryRecordsAndUnknownStarts()
    {
        var value = Read<QueueSyncEventsValue>(Multi, "sync");
        Assert.Equal(95, value.Events.Items.Count(item => item.Kind == "wait"));
        Assert.Equal(245, value.Events.Items.Count(item => item.Kind == "signal"));
        var first = value.Events.Items[0];
        Assert.Null(first.StartNs);
        Assert.Null(first.StartTimestampNs);
        Assert.Equal("unknown", first.StartAvailability);
        Assert.False(first.IntersectsCapture);
        Assert.True(first.ViewerIntervalEndNs < 0);
    }

    [Theory]
    [InlineData("scope")]
    [InlineData("query")]
    [InlineData("schema")]
    [InlineData("uiModuleSha256")]
    public void RejectsUnrelatedOrUnverifiedSnapshot(string field)
    {
        var (body, decoder) = Body(Multi, "metrics");
        body[field] = "unrelated";
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder));
    }

    [Theory]
    [InlineData("total", -1)]
    [InlineData("returned", 63)]
    [InlineData("offset", 1)]
    [InlineData("nextCursor", 65)]
    public void RejectsIncompleteOrSkippedPages(string field, int replacement)
    {
        var (body, decoder) = Body(Multi, "metrics");
        body["page"]![field] = replacement;
        // Request stays fixed even if the reply offset changes.
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder, cursor: 0));
    }

    [Fact]
    public void RejectsCrossDecoderMetricKeysAndIncorrectDisplayTime()
    {
        var (body, decoder) = Body(Multi, "samplesHead");
        var foreign = Read<TimelineSamplesValue>(SingleOld, "samplesHead").Metric.Key;
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder, key: foreign));
        Assert.Throws<BridgeSchemaException>(() => Project(body, "2026.3.1.1 (unverified)"));
        body["page"]!["items"]![0]!["displayTimeNs"] = 0;
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder));
    }

    [Fact]
    public void RepeatedOrReorderedSourceOrdinalsFailClosure()
    {
        var (body, decoder) = Body(Multi, "samplesHead");
        body["page"]!["items"]![1]!["sourceOrdinal"] = 0;
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder));
    }

    [Fact]
    public void MissingSampleValueDoesNotBecomeZeroOrSuccess()
    {
        var (body, decoder) = Body(Multi, "samplesHead");
        var sample = body["page"]!["items"]![0]!;
        sample["value"] = null;
        sample["displayValid"] = false;
        sample["availability"] = "unavailable";
        var value = Assert.IsType<TimelineSamplesValue>(Project(body, decoder));
        Assert.Null(value.Samples.Items[0].Value);
        Assert.Equal("unavailable", value.Samples.Items[0].Availability);
        sample["availability"] = "available";
        Assert.Throws<BridgeSchemaException>(() => Project(body, decoder));
    }

    [Fact]
    public void ExactJoinClosesAll95WaitsAndStablePagination()
    {
        var events = Read<QueueSyncEventsValue>(Multi, "sync").Events.Items;
        var matches = MatchQueueSynchronizationWrapper.Match(events, 0, 500);
        Assert.Equal(95, matches.TotalCount);
        Assert.All(matches.Items, item =>
        {
            Assert.Equal("matched", item.State);
            var signal = Assert.Single(item.Signals).Signal;
            Assert.NotEqual(item.Wait.QueueIndex, signal.QueueIndex);
            Assert.Equal(item.Wait.EndTimestampNs, signal.EndTimestampNs);
        });
        Assert.Null(matches.Items[0].Signals[0].IntervalStartToSignalNs);
        var first = MatchQueueSynchronizationWrapper.Match(events, 0, 40);
        var second = MatchQueueSynchronizationWrapper.Match(events, first.NextCursor!.Value, 40);
        var last = MatchQueueSynchronizationWrapper.Match(events, second.NextCursor!.Value, 40);
        Assert.Null(last.NextCursor);
        Assert.Equal(matches.Items.Select(item => item.Wait.Key),
            first.Items.Concat(second.Items).Concat(last.Items).Select(item => item.Wait.Key));
    }

    [Theory]
    [InlineData("sameQueue")]
    [InlineData("differentValue")]
    [InlineData("differentEnd")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    public void JoinDoesNotGuessNearestSignalOrDropAmbiguity(string mutation)
    {
        var all = Read<QueueSyncEventsValue>(Multi, "sync").Events.Items;
        var pair = MatchQueueSynchronizationWrapper.Match(all, 0, 1).Items[0];
        var wait = pair.Wait;
        var signal = pair.Signals[0].Signal;
        QueueSyncEventFact[] events = mutation switch
        {
            "sameQueue" => [wait, signal with { QueueIndex = wait.QueueIndex }],
            "differentValue" => [wait, signal with { Objects = [signal.Objects[0] with { Value = "999999" }] }],
            "differentEnd" => [wait, signal with { EndTimestampNs = (long.Parse(signal.EndTimestampNs) + 1).ToString() }],
            "missing" => [wait],
            _ => [wait, signal, signal with { Key = "sync-event/999", SourceOrdinal = 999 }],
        };
        var result = Assert.Single(MatchQueueSynchronizationWrapper.Match(events, 0, 1).Items);
        Assert.Equal(mutation == "ambiguous" ? "ambiguous" : "unresolved", result.State);
        Assert.Equal(mutation == "ambiguous" ? 2 : 0, result.Signals.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LargeSamplePagesStayWithinByteBudgetWithoutSkippingSamples(bool compact)
    {
        var head = Read<TimelineSamplesValue>(Multi, "samplesHead");
        var items = Enumerable.Range(0, 10000).Select(index => head.Samples.Items[0] with { SourceOrdinal = index }).ToArray();
        var original = OperationResult.Success(head with { Samples = new(items, 0, 10000, 69349, 10000, true, 10000) });
        var fitted = ResponseBudget.Fit("trace.timeline-samples", original, true, compact);
        var page = Assert.IsType<TimelineSamplesValue>(fitted.Value).Samples;
        Assert.InRange(page.ReturnedCount, 1, 9999);
        Assert.Equal(page.ReturnedCount, page.NextCursor);
        Assert.Equal(69349, page.TotalCount);
        Assert.Equal(items.Take(page.ReturnedCount), page.Items);
        Assert.True(JsonRenderer.Render(new("trace.timeline-samples", SchemaVersion.V2, fitted), compact).WithinBound);
    }

    [Fact]
    public void CliRequiresOnlySemanticTimelineScopeAndEnforcesBounds()
    {
        const string key = "t0123456789abcdef:r1:s0";
        Assert.False(CommandLine.Parse(["trace.timeline-samples", "fixture.ngfx-gputrace"]).IsSuccess);
        Assert.True(CommandLine.Parse(["trace.timeline-samples", "fixture.ngfx-gputrace", "--metric-key", key, "--limit", "10000"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.timeline-samples", "fixture.ngfx-gputrace", "--metric-key", "r1:s0"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.timeline-metrics", "fixture.ngfx-gputrace", "--metric-key", key]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.timeline-metrics", "fixture.ngfx-gputrace", "--event-ordinal", "1773"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.timeline-metrics", "fixture.ngfx-gputrace", "--limit", "10001"]).IsSuccess);
        Assert.False(CommandLine.Parse(["match-queue-sync", "fixture.ngfx-gputrace", "--limit", "501"]).IsSuccess);
    }

    private static T Read<T>(string fixture, string query)
    {
        var (body, decoder) = Body(fixture, query);
        return Assert.IsType<T>(Project(body, decoder));
    }

    private static (JsonNode Body, string Decoder) Body(string fixture, string query)
    {
        using var doc = FixtureBridge.Load(fixture);
        return (JsonNode.Parse(doc.RootElement.GetProperty("queries").GetProperty(query).GetRawText())!,
            doc.RootElement.GetProperty("oracle").GetProperty("decoderVersion").GetString()!);
    }

    private static object Project(JsonNode body, string decoder, string? key = null, int? cursor = null)
    {
        using var doc = JsonDocument.Parse(body.ToJsonString());
        return ViewerTimelineReader.Project(doc.RootElement, Trace, body["query"]!.GetValue<string>(),
            key ?? body["metric"]?["key"]?.GetValue<string>(), cursor ?? body["page"]!["offset"]!.GetValue<int>(),
            body["page"]!["limit"]!.GetValue<int>(), decoder);
    }
}
