using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Contracts;
using Xunit;

namespace NsightAnalyzer.Tests;

/// <summary>
/// DXR state objects observed on the real Blackwell street traces: every shader
/// of one state object reports the DXIL library hash, its pipeline label is
/// empty, and a second state object in the same range reuses the export names.
/// The Viewer's Shader Pipelines proxy sorts rows by samples, the Source panel
/// lists correlated shaders by label in inventory order, and RT Live State
/// lists every TraceRay call site of the range by "Callsite #N in export".
/// </summary>
public sealed class RayTracingShaderTests
{
    private const string Scope = "0.2.12.71.0";
    private const string FirstLibrary = "0xaacfa17a8d1c55d1";
    private const string SecondLibrary = "0x3811f63474ecb26d";

    [Fact]
    public void SharedLibraryHashSelectsTheExactExportAndItsRepeatedSourceLabel()
    {
        using var inventory = Inventory();
        var selection = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);
        Assert.Equal("RayGen", selection.Shader.Name);
        Assert.Equal([1, 1], selection.Shader.TreePath);
        Assert.Equal(0, selection.SelectorOccurrence);
        Assert.Equal("RayGen", selection.ComboLabel);
        Assert.Equal(1, selection.ComboOccurrence);
        Assert.Equal(["Miss", "RayGen", "Miss", "RayGen", "main"], selection.ComboLabels);
        Assert.Equal(3, selection.ComboIndex);
        Assert.True(selection.VerifyComboList);

        var miss = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Miss", SecondLibrary, 0);
        Assert.Equal((2, 1), (miss.ComboIndex, miss.ComboOccurrence));
        var first = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Ray Generation", FirstLibrary, 0);
        Assert.Equal((1, 0, false), (first.ComboIndex, first.ComboOccurrence, first.VerifyComboList));
    }

    [Fact]
    public void RepeatedSourceLabelMustCloseAgainstTheViewerShaderList()
    {
        using var inventory = Inventory();
        var selection = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);

        using var exact = Source(inventory, selection, comboIndex: 3);
        var value = BridgeProjection.ProjectShaderSource(exact.RootElement, null, Scope, selection, 0, 20);
        Assert.Equal(("RayGen", SecondLibrary, ""), (value.Shader.Name, value.Shader.Hash, value.Shader.Pipeline));

        using var otherStateObject = Source(inventory, selection, comboIndex: 1);
        Assert.Throws<BridgeSchemaException>(() => BridgeProjection.ProjectShaderSource(
            otherStateObject.RootElement, null, Scope, selection, 0, 20));

        using var unlisted = Source(inventory, selection, comboIndex: 3, includeCombos: false);
        Assert.Equal("trace.shader_source_identity_ambiguous",
            Assert.Throws<BridgeFactUnavailableException>(() => BridgeProjection.ProjectShaderSource(
                unlisted.RootElement, null, Scope, selection, 0, 20)).Code);

        using var differentList = Source(inventory, selection, comboIndex: 3,
            comboItems: ["Miss", "RayGen", "Miss", "RayGen"]);
        Assert.Equal("trace.shader_source_identity_ambiguous",
            Assert.Throws<BridgeFactUnavailableException>(() => BridgeProjection.ProjectShaderSource(
                differentList.RootElement, null, Scope, selection, 0, 20)).Code);
    }

    [Fact]
    public void SelectorEchoMustCarryTheWholeShaderIdentity()
    {
        using var inventory = Inventory();
        var selection = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);
        using var source = Source(inventory, selection, comboIndex: 3);
        var root = JsonNode.Parse(source.RootElement.GetRawText())!;
        root["modelSelector"]!["requiredCells"] = JsonNode.Parse("""[{"column":0,"value":"Ray Generation"}]""");
        using var hashOnly = JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => BridgeProjection.ProjectShaderSource(
            hashOnly.RootElement, null, Scope, selection, 0, 20));
    }

    [Fact]
    public void OnlyTheOnScreenProviderOfASharedLibraryIsEligible()
    {
        using var inventory = Inventory();
        var selection = BridgeProjection.ResolveShaderSourceSelection(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);
        using var withStale = Source(inventory, selection, comboIndex: 3, staleProvider: true, markOnScreen: true);
        var value = BridgeProjection.ProjectShaderSource(withStale.RootElement, null, Scope, selection, 0, 20);
        Assert.Equal(7, Assert.Single(value.Views).AttributedSampleCount);

        using var ambiguous = Source(inventory, selection, comboIndex: 3, staleProvider: true, markOnScreen: false);
        Assert.Throws<BridgeSchemaException>(() => BridgeProjection.ProjectShaderSource(
            ambiguous.RootElement, null, Scope, selection, 0, 20));
    }

    [Fact]
    public void RtLiveStateReturnsOnlyTheCallSitesOfTheExactLibraryExport()
    {
        using var inventory = Inventory();
        var shader = BridgeProjection.ResolveRtLiveStateShader(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);
        using var live = LiveState(inventory, LiveStateRows());
        var value = BridgeProjection.ProjectRtLiveState(live.RootElement, null, Scope, shader, 0, 20);
        Assert.Equal("available", value.CallSiteAvailability);
        Assert.Equal(2, value.RangeCallSiteCount);
        Assert.Equal("dxil (3811f63474ecb26d)", value.SourceFile);
        var site = Assert.Single(value.CallSites.Items);
        Assert.Equal(("RayGen", 1, 3506, 5L, 2L), (site.Function, site.CallSiteIndex!.Value,
            site.Location.Line!.Value, site.LiveStateBytes!.Value, site.LiveStateValues!.Value));
        Assert.Equal(("available", 166L), (site.DependencyAttributedSamples.Availability,
            site.DependencyAttributedSamples.Count!.Value));
        Assert.Equal(["Long Scoreboard", "Short Scoreboard"],
            site.DependencyAttributedSamples.Stalls.Select(stall => stall.Reason));
        var context = Assert.Single(site.CallingContexts);
        Assert.Equal(1, context.ContextIndex);
        // Ordered by the value's own index; the Viewer's row order is not stable.
        Assert.Equal([(0, 4L, 3260), (1, 1L, 1416)], context.LiveValues.Select(liveValue =>
            (liveValue.ValueIndex!.Value, liveValue.LiveStateBytes!.Value, liveValue.Location.Line!.Value)));
        Assert.All(context.LiveValues, liveValue =>
            Assert.Equal(("empty", 0L), (liveValue.DependencyAttributedSamples.Availability,
                liveValue.DependencyAttributedSamples.Count!.Value)));

        var miss = BridgeProjection.ResolveRtLiveStateShader(
            inventory.RootElement, null, Scope, "Miss", SecondLibrary, 0);
        var none = BridgeProjection.ProjectRtLiveState(live.RootElement, null, Scope, miss, 0, 20);
        Assert.Equal(("empty", 0, 2), (none.CallSiteAvailability, none.CallSites.TotalCount, none.RangeCallSiteCount));
    }

    [Fact]
    public void RtLiveStateRejectsNonRayTracingStagesAndUnattributableRows()
    {
        using var inventory = Inventory();
        Assert.Equal("trace.rt_live_state_stage_unsupported",
            Assert.Throws<BridgeScopeUnsupportedException>(() => BridgeProjection.ResolveRtLiveStateShader(
                inventory.RootElement, null, Scope, "Compute", "0x75f4818ebb97f5bc", 0)).Code);

        var shader = BridgeProjection.ResolveRtLiveStateShader(
            inventory.RootElement, null, Scope, "Ray Generation", SecondLibrary, 0);
        var rows = LiveStateRows();
        rows[0] = rows[0] with { Location = "raygen.hlsl:120" };
        using var hlsl = LiveState(inventory, rows);
        Assert.Equal("trace.rt_live_state_identity_unavailable",
            Assert.Throws<BridgeFactUnavailableException>(() => BridgeProjection.ProjectRtLiveState(
                hlsl.RootElement, null, Scope, shader, 0, 20)).Code);

        var unclosed = LiveStateRows();
        unclosed[4] = unclosed[4] with { ChildCount = 3 };
        using var open = LiveState(inventory, unclosed);
        Assert.Throws<BridgeSchemaException>(() => BridgeProjection.ProjectRtLiveState(
            open.RootElement, null, Scope, shader, 0, 20));
    }

    private sealed record ShaderRow(int[] Path, string Stage, string Name, string? Hash, int ChildCount, long Samples);

    internal static JsonDocument Inventory()
    {
        ShaderRow[] rows =
        [
            new([0], "ID3D12StateObject", "", null, 2, 0),
            new([0, 0], "Miss", "Miss", FirstLibrary, 0, 0),
            new([0, 1], "Ray Generation", "RayGen", FirstLibrary, 0, 0),
            new([1], "ID3D12StateObject", "", null, 2, 0),
            new([1, 0], "Miss", "Miss", SecondLibrary, 0, 102),
            new([1, 1], "Ray Generation", "RayGen", SecondLibrary, 0, 7),
            new([2], "Compute", "main", "0x75f4818ebb97f5bc", 0, 77),
        ];
        var root = JsonNode.Parse(FixtureBridge.Load("range-shaders-gbufferpass.json").RootElement.GetRawText())!;
        var export = root["models"]!.AsArray().Single(model =>
            model!["class"]!.GetValue<string>().EndsWith("SampleItemTreeModel", StringComparison.Ordinal))!["export"]!;
        var nodes = new JsonArray();
        for (var ordinal = 0; ordinal < rows.Length; ordinal++)
        {
            var row = rows[ordinal];
            var samples = new long[17];
            samples[13] = row.Samples;
            nodes.Add(JsonSerializer.SerializeToNode(new
            {
                cells = new object[]
                {
                    new { column = 0, display = row.Stage },
                    new { column = 2, display = row.Name },
                    new { column = 3, display = row.Hash ?? "--" },
                    new { column = 4, display = row.Hash is null ? "--" : "DXIL" },
                    new { column = 5, display = row.Hash is null ? "--" : $"dxil ({row.Hash[2..]})" },
                    new { column = 6, display = samples },
                    new { column = 13, display = new long[17] },
                },
                childCount = row.ChildCount,
                depth = row.Path.Length - 1,
                ordinal,
                path = row.Path,
                row = row.Path[^1],
            }));
        }
        export["nodes"] = nodes;
        export["totalCount"] = nodes.Count;
        export["returnedCount"] = nodes.Count;
        return JsonDocument.Parse(root.ToJsonString());
    }

    private static JsonDocument Source(
        JsonDocument inventory,
        ShaderSourceSelection selection,
        int comboIndex,
        bool includeCombos = true,
        string[]? comboItems = null,
        bool staleProvider = false,
        bool markOnScreen = false)
    {
        var root = JsonNode.Parse(inventory.RootElement.GetRawText())!.AsObject();
        var key = selection.Shader;
        root["modelSelectionMatchesTarget"] = true;
        root["comboSelectionMatchesTarget"] = true;
        root["modelSelectionTargetProviderReady"] = true;
        root["targetModelSelection"] = JsonSerializer.SerializeToNode(new
        {
            // The sorted proxy places this state object first.
            path = new[] { 0, 0 },
            cells = new[] { key.Stage, "", key.Name, key.Hash },
        });
        root["targetModelSelectionParent"] = JsonSerializer.SerializeToNode(new { cells = new[] { "ID3D12StateObject", "", "" } });
        root["modelSelector"] = JsonSerializer.SerializeToNode(new
        {
            kind = "match",
            column = 3,
            occurrence = selection.SelectorOccurrence,
            value = key.Hash,
            requiredCells = JsonNode.Parse(BridgeProjection.ShaderSourceRequiredCells(selection)),
            requiredCellsValid = true,
        });
        root["comboSelectionDerivedShaderName"] = key.Name;
        root["comboSelectionDerivedPipelineName"] = "";
        root["currentComboSelection"] = JsonSerializer.SerializeToNode(new { index = comboIndex, text = key.Name });
        var items = comboItems ?? [.. selection.ComboLabels];
        if (includeCombos)
        {
            root["combos"] = JsonSerializer.SerializeToNode(new object[]
            {
                new { count = 1, currentIndex = 0, currentText = "DXIL", hasMoreItems = false, itemOffset = 0,
                    items = new[] { new { text = "DXIL" } } },
                new { count = items.Length, currentIndex = comboIndex, currentText = key.Name, hasMoreItems = false,
                    itemOffset = 0, items = items.Select(text => new { text }).ToArray() },
            });
        }
        else
        {
            root.Remove("combos");
        }

        var models = new JsonArray { SourceModel("current", key.Hash!, 7, markOnScreen) };
        if (staleProvider)
        {
            models.Add(SourceModel("stale", key.Hash!, 3, false));
        }
        root["models"] = models;
        return JsonDocument.Parse(root.ToJsonString());
    }

    private static JsonNode SourceModel(string parentId, string hash, long samples, bool onScreen) =>
        JsonSerializer.SerializeToNode(new
        {
            @class = "NV::SourceCorrelation::SourceModel",
            parentId,
            attachedViews = onScreen
                ? new object[] { new { viewClass = "NV::UI::TableView", visible = true } }
                : [],
            export = new
            {
                totalCountExact = true,
                truncated = false,
                returnedCount = 2,
                totalCount = 2,
                headers = Array.Empty<object>(),
                nodes = new object[]
                {
                    new { ordinal = 0, path = new[] { 0 }, cells = new object[] {
                        new { column = 3, display = $"dxil ({hash[2..]})" } } },
                    new { ordinal = 1, path = new[] { 1 }, cells = new object[] {
                        new { column = 0, display = "1" }, new { column = 2, display = "1" },
                        new { column = 3, display = "%1 = fmul fast float %0, %0" },
                        new { column = 4, display = new[] { 0L, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, samples } } } },
                },
            },
        })!;

    private sealed record LiveRow(int Depth, int[] Path, int ChildCount, string Name, string Location,
        long Bytes, long Values, long[] Samples, string Preview);

    private static LiveRow[] LiveStateRows()
    {
        var site = new long[17];
        site[9] = 72;
        site[13] = 94;
        return
        [
            new(0, [0], 1, "Callsite #1 in RayGen", "dxil (aacfa17a8d1c55d1):4120", 6, 3, [], "call void @dx.op.traceRay"),
            new(1, [0, 0], 1, "Calling Context #1", "dxil (aacfa17a8d1c55d1):4120", 6, 3, [], "call void @dx.op.traceRay"),
            new(2, [0, 0, 0], 0, "Live Value #0", "dxil (aacfa17a8d1c55d1):2365", 6, 3, [], "%1570 = xor i32 %1569, %1568"),
            new(0, [1], 1, "Callsite #1 in RayGen", "dxil (3811f63474ecb26d):3506", 5, 2, site, "call void @dx.op.traceRay"),
            new(1, [1, 0], 2, "Calling Context #1", "dxil (3811f63474ecb26d):3506", 5, 2, site, "call void @dx.op.traceRay"),
            new(2, [1, 0, 0], 0, "Live Value #1", "dxil (3811f63474ecb26d):1416", 1, 1, [], "%881 = icmp eq i32 %793, 0"),
            new(2, [1, 0, 1], 0, "Live Value #0", "dxil (3811f63474ecb26d):3260", 4, 1, [], "%2484 = xor i32 %2483, %2482"),
        ];
    }

    private static JsonDocument LiveState(JsonDocument inventory, LiveRow[] rows)
    {
        var root = JsonNode.Parse(inventory.RootElement.GetRawText())!.AsObject();
        root["panelActivationMatches"] = true;
        root["models"] = JsonSerializer.SerializeToNode(new object[]
        {
            new
            {
                @class = "NV::ShaderProfiler::UI::TraceRayLiveStateItemTreeModel",
                objectName = "TraceRayLiveStateItemTreeModel",
                export = new
                {
                    totalCountExact = true,
                    truncated = false,
                    returnedCount = rows.Length,
                    totalCount = rows.Length,
                    headers = new object[]
                    {
                        new { column = 0, display = "Name" },
                        new { column = 1, display = "Source Location" },
                        new { column = 2, display = "Live State Bytes" },
                        new { column = 3, display = "Live State Values" },
                        new { column = 4, display = "Dependency-Attributed Samples" },
                        new { column = 6, display = "Source Preview" },
                    },
                    nodes = rows.Select((row, ordinal) => new
                    {
                        cells = new object[]
                        {
                            new { column = 0, display = row.Name },
                            new { column = 1, display = row.Location },
                            new { column = 2, display = row.Bytes },
                            new { column = 3, display = row.Values },
                            new { column = 4, display = row.Samples },
                            new { column = 6, display = row.Preview },
                        },
                        childCount = row.ChildCount,
                        depth = row.Depth,
                        ordinal,
                        path = row.Path,
                    }).ToArray(),
                },
            },
        });
        return JsonDocument.Parse(root.ToJsonString());
    }
}
