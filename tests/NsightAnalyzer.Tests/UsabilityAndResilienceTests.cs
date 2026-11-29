using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Wrappers;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class UsabilityAndResilienceTests
{
    [Fact]
    public void EmptyUnnamedWarpMetricsViewsAreSkippedWhileNonEmptyUnnamedStillFail()
    {
        using var fixture = FixtureBridge.Load("range-metrics-gbufferpass.json");
        var baseline = BridgeProjection.ProjectRangeMetrics(fixture.RootElement, 1773, null, [], 0, int.MaxValue);
        var root = JsonNode.Parse(fixture.RootElement.GetRawText())!;
        root["metricViews"]!.AsArray().Add(JsonNode.Parse("""
            {"export":{"emptyModel":true,"totalCountExact":true,"truncated":false,"totalCount":0,"returnedCount":0,"headers":[],"nodes":[]}}
            """)!);
        using var withEmpty = JsonDocument.Parse(root.ToJsonString());
        var projected = BridgeProjection.ProjectRangeMetrics(withEmpty.RootElement, 1773, null, [], 0, int.MaxValue);
        Assert.Equal(baseline.TableCount, projected.TableCount);
        Assert.Equal(baseline.Metrics.TotalCount, projected.Metrics.TotalCount);
        Assert.Equal(
            RangeMetricSnapshotReader.CatalogSignature(fixture.RootElement),
            RangeMetricSnapshotReader.CatalogSignature(withEmpty.RootElement));

        using var catalogFixture = FixtureBridge.LoadMetricCatalog("range-metrics-gbufferpass.json");
        var catalogBaseline = BridgeProjection.ProjectRangeMetricCatalog(catalogFixture.RootElement, 1773, null, 0, 200);
        var catalogRoot = JsonNode.Parse(catalogFixture.RootElement.GetRawText())!;
        catalogRoot["metricViews"]!.AsArray().Add(JsonNode.Parse("""
            {"export":{"catalogOnly":true,"emptyModel":true,"totalCountExact":true,"truncated":false,"rowCount":0,"columnCount":0,"headers":[]}}
            """)!);
        using var catalogWithEmpty = JsonDocument.Parse(catalogRoot.ToJsonString());
        var catalogProjected = BridgeProjection.ProjectRangeMetricCatalog(catalogWithEmpty.RootElement, 1773, null, 0, 200);
        Assert.Equal(catalogBaseline.Tables.TotalCount, catalogProjected.Tables.TotalCount);

        // A non-empty unnamed table is still a schema violation.
        var badRoot = JsonNode.Parse(fixture.RootElement.GetRawText())!;
        badRoot["metricViews"]!.AsArray().Add(JsonNode.Parse("""
            {"export":{"emptyModel":false,"totalCountExact":true,"truncated":false,"totalCount":1,"returnedCount":1,"headers":[],"nodes":[{"ordinal":0,"path":[0],"cells":[]}]}}
            """)!);
        using var malformed = JsonDocument.Parse(badRoot.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() =>
            BridgeProjection.ProjectRangeMetrics(malformed.RootElement, 1773, null, [], 0, int.MaxValue));
    }

    [Fact]
    public void PendingEllipsisDependencySamplesDegradePerRowWithoutAbortingShaderInventory()
    {
        using var original = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var root = JsonNode.Parse(original.RootElement.GetRawText())!;
        var model = root["models"]!.AsArray().Single(m => m!["class"]!.GetValue<string>().EndsWith("SampleItemTreeModel"))!;
        var firstLeaf = model["export"]!["nodes"]!.AsArray().First(n => n!["childCount"]?.GetValue<int>() == 0)!;
        var targetOrdinal = firstLeaf["ordinal"]!.GetValue<int>();
        firstLeaf["cells"]!.AsArray().Single(c => c!["column"]!.GetValue<int>() == 13)!["display"] = "...";
        using var pending = JsonDocument.Parse(root.ToJsonString());

        var shaders = BridgeProjection.ProjectRangeShaders(pending.RootElement, null, "0.2.12.71.0", null, null, 0, int.MaxValue);
        var row = shaders.Shaders.Items.Single(item => item.Key.PreorderOrdinal == targetOrdinal);
        Assert.Null(row.DependencyAttributedSampleCount);
        Assert.Equal("pending", row.DependencySampleAvailability);
    }

    [Fact]
    public void RangeShadersSupportSampledOnlyStageFilterAndSamplesDescSort()
    {
        using var fixture = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var all = BridgeProjection.ProjectRangeShaders(fixture.RootElement, null, "0.2.12.71.0", null, null, 0, int.MaxValue);
        var filtered = BridgeProjection.ProjectRangeShaders(
            fixture.RootElement, null, "0.2.12.71.0", null, null, 0, int.MaxValue,
            sampledOnly: true, sort: "samples-desc", stageContains: "pixel");

        Assert.NotEmpty(filtered.Shaders.Items);
        Assert.True(filtered.Shaders.TotalCount <= all.Shaders.TotalCount);
        Assert.All(filtered.Shaders.Items, item =>
        {
            Assert.True(item.SampleCount > 0);
            Assert.Contains("pixel", item.Key.Stage, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Equal(
            filtered.Shaders.Items.Select(item => item.SampleCount).OrderDescending(),
            filtered.Shaders.Items.Select(item => item.SampleCount));
    }

    [Fact]
    public void FrameCounterFileParsesTransposedCountersAndFrames()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nsa-frame-{Guid.NewGuid():N}.xls");
        try
        {
            File.WriteAllText(path,
                "dram__sectors.avg.pct_of_peak_sustained_elapsed\t7.23\t22.14\t19.24\n" +
                "gr__compute_cycles_active_queue_async.sum\t1861770\t2539490\t2767540\n");
            var (columns, rows) = CounterExportReader.ReadFrameFile(path);
            Assert.Equal(2, columns.Count);
            Assert.Equal("%", columns[0].Unit);
            Assert.Null(columns[1].Unit);
            Assert.Equal(3, rows.Count);
            Assert.Equal(["Frame 0", "Frame 1", "Frame 2"], rows.Select(r => r.RangeName));
            Assert.Equal("22.14", rows[1].Cells[1]);
            Assert.Equal("2767540", rows[2].Cells[2]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void TraceEventsContextFiltersAndActionOnlyPredicateWorkAsDeclared()
    {
        Assert.True(CommandLine.Parse([
            "trace.events", "t.ngfx-gputrace", "--within-event-ordinal", "3907",
            "--name-contains", "Dispatch", "--action-only", "--limit", "50"
        ]).IsSuccess);
        Assert.True(CommandLine.Parse([
            "trace.events", "t.ngfx-gputrace", "--around-event-ordinal", "100",
            "--before", "3", "--after", "10", "--action-only"
        ]).IsSuccess);
        Assert.False(CommandLine.Parse([
            "trace.events", "t.ngfx-gputrace", "--around-event-ordinal", "100", "--cursor", "0"
        ]).IsSuccess);
        Assert.False(CommandLine.Parse([
            "trace.events", "t.ngfx-gputrace", "--before", "5"
        ]).IsSuccess);

        Assert.False(ViewerEventsReader.IsActionEvent("ResourceBarrier(UINT NumBarriers = 42)"));
        Assert.False(ViewerEventsReader.IsActionEvent("SetDescriptorHeaps(...)"));
        Assert.False(ViewerEventsReader.IsActionEvent("SetComputeRoot32BitConstants(...)"));
        Assert.False(ViewerEventsReader.IsActionEvent("SetPipelineState(...)"));
        Assert.True(ViewerEventsReader.IsActionEvent("SetPipelineState1(ID3D12StateObject)"));
        Assert.True(ViewerEventsReader.IsActionEvent("DispatchRays(...)"));
        Assert.True(ViewerEventsReader.IsActionEvent("ID3D12CommandList (37)"));
    }

    [Fact]
    public async Task BatchRunnerExecutesMultipleCommandsAndHonorsStopOnError()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nsa-batch-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """
                {
                  "commands": [
                    { "id": "v", "operation": "version", "args": [] },
                    { "id": "bad", "operation": "describe", "args": ["not-an-op"] },
                    { "id": "d", "operation": "describe", "args": ["trace.info"] }
                  ]
                }
                """);
            var parsed = CommandLine.Parse(["batch", "t.ngfx-gputrace", "--commands-file", path]);
            Assert.True(parsed.IsSuccess, parsed.Error);
            var continued = await BatchRunner.ExecuteAsync(parsed.Command!);
            Assert.True(continued.IsSuccess);
            var continuedValue = Assert.IsType<BatchValue>(continued.Value);
            Assert.Equal((3, 2, 1, false, "notOpened"),
                (continuedValue.TotalCount, continuedValue.SucceededCount, continuedValue.FailedCount,
                 continuedValue.StoppedEarly, continuedValue.SessionDisposition));

            var stopParsed = CommandLine.Parse(["batch", "t.ngfx-gputrace", "--commands-file", path, "--stop-on-error"]);
            var stopped = await BatchRunner.ExecuteAsync(stopParsed.Command!);
            var stoppedValue = Assert.IsType<BatchValue>(stopped.Value);
            Assert.Equal((3, 1, 1, true),
                (stoppedValue.TotalCount, stoppedValue.SucceededCount, stoppedValue.FailedCount, stoppedValue.StoppedEarly));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ConciseProjectionTruncatesHugeEventDescriptionsAndCompactsMetricsAndMetadata()
    {
        var hugeDescription = "ResourceBarrier(" + new string('x', 2000) + ")";
        var events = new TraceEventsValue(new(
            [new(new(10, [0, 1], null, hugeDescription), 1, 0, null, null, null, null, null, null, null)],
            0, 20, 1, 1, false, null));
        var briefEventJson = JsonRenderer.Render(new("trace.events", SchemaVersion.V2,
            AgentResponseProjection.Apply(OperationResult.Success(events), detail: false))).Json;
        var detailEventJson = JsonRenderer.Render(new("trace.events", SchemaVersion.V2,
            AgentResponseProjection.Apply(OperationResult.Success(events), detail: true))).Json;
        Assert.True(Encoding.UTF8.GetByteCount(briefEventJson) < Encoding.UTF8.GetByteCount(detailEventJson) / 3);
        Assert.Contains("...", briefEventJson);
        Assert.Contains(hugeDescription, detailEventJson);

        var metadata = new CaptureMetadataValue(
            new("a.ngfx-gputrace", 10, DateTime.UnixEpoch, "localWeak", "id", null),
            "wholeTrace",
            new([
                new([new("System Info", 0), new("GPU", 0)], "GPU Name", 0, 0, "RTX 4090", "available"),
                new([new("System Info", 0), new("GPU", 0)], "Clocks", 0, 1, null, "unavailable"),
            ], 0, 20, 2, 2, false, null));
        var briefMetaJson = JsonRenderer.Render(new("trace.metadata", SchemaVersion.V2,
            AgentResponseProjection.Apply(OperationResult.Success(metadata), detail: false))).Json;
        var detailMetaJson = JsonRenderer.Render(new("trace.metadata", SchemaVersion.V2,
            AgentResponseProjection.Apply(OperationResult.Success(metadata), detail: true))).Json;
        Assert.True(Encoding.UTF8.GetByteCount(briefMetaJson) < Encoding.UTF8.GetByteCount(detailMetaJson));
        Assert.Contains("System Info / GPU", briefMetaJson);
        Assert.Contains("\"unavailable\"", briefMetaJson);
    }

    [Fact]
    public void InspectPassSectionErrorsSurviveBriefProjectionAndRecoveryHandlesSourceUnavailable()
    {
        var eventFact = new EventFact(new(10, [0, 1], "1 - 5", "Pass"), 1, 0, null, null, null, null, null, null, "1.0 ms");
        var metricError = new OperationError(ErrorCategory.Unavailable, "trace.range_metrics_unavailable", "unavailable");
        var pass = InspectPassWrapper.Project(
            new(eventFact, 0, 0, [], [], null, null, new WrapperContext(new WrapperDeadline(1000)),
                RangeSections.Metrics, new Dictionary<string, OperationError> { ["metrics"] = metricError }),
            5);
        Assert.Null(pass.Metrics);
        Assert.Single(pass.SectionErrors!);
        var briefJson = JsonRenderer.Render(new("inspect-pass", SchemaVersion.V2,
            AgentResponseProjection.Apply(OperationResult.Success(pass), detail: false))).Json;
        Assert.Contains("sectionErrors", briefJson);
        Assert.Contains("trace.range_metrics_unavailable", briefJson);

        var recovery = ErrorRecoveryPolicy.For("trace.shader-source",
            new(ErrorCategory.Unavailable, "trace.shader_source_unavailable", "no source"));
        Assert.Equal("trace.shader-profile", recovery.Operation);
    }
}
