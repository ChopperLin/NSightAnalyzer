using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using Xunit;

namespace NsightAnalyzer.Tests;

/// <summary>
/// Shader debug information on Viewer 2026.3.1: the Search Paths lists are
/// checkable path lists stored as two QStringList variants. The fixture string
/// is exactly what the Viewer itself wrote after a path was added through
/// Tools > Options; a plain path in the same key is ignored by the Viewer.
/// </summary>
public sealed class ViewerSearchPathSettingsTests
{
    private const string Path = "E:/Code/RTXGI-sharcplus/Bin/x64/shaders/Pathtracer/dxil/Shaders/PDB";

    private static string ViewerWritten() => File.ReadAllText(
        System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "viewer-search-path-variant.txt")).Trim();

    [Fact]
    public void EncodingReproducesTheViewerWrittenValueByteForByte()
    {
        Assert.Equal(ViewerWritten(), ViewerSearchPathSettings.Encode([Path], [Path]));
    }

    [Fact]
    public void DecodingRoundTripsAndRejectsPlainPaths()
    {
        var decoded = ViewerSearchPathSettings.Decode(ViewerWritten());
        Assert.NotNull(decoded);
        Assert.Equal([Path], decoded!.Value.All);
        Assert.Equal([Path], decoded.Value.Enabled);
        Assert.Empty(ViewerSearchPathSettings.Decode("")!.Value.All);
        Assert.Empty(ViewerSearchPathSettings.Decode("")!.Value.Enabled);
        Assert.Null(ViewerSearchPathSettings.Decode(Path));
        // A list long enough that a length byte is ',' (0x2C) forces Qt's quoting.
        var many = Enumerable.Range(0, 3).Select(index => $"C:/p{index}/{new string('x', 17)}").ToArray();
        var encoded = ViewerSearchPathSettings.Encode(many, many[..1]);
        var again = ViewerSearchPathSettings.Decode(encoded)!.Value;
        Assert.Equal(many, again.All);
        Assert.Equal(many[..1], again.Enabled);
    }

    [Fact]
    public void ValuesAreReplacedOrInsertedOnlyInTheSearchPathSection()
    {
        const string text = "[Other]\r\nShaderDebugInfo=keep\r\n\r\n[NomadCorePlugin.SearchPaths]\r\nShaderDebugInfo=\r\nShaderSource=x\r\n";
        var written = ViewerSearchPathSettings.WriteValue(text, "ShaderDebugInfo", "NEW");
        Assert.Contains("[Other]\r\nShaderDebugInfo=keep", written);
        Assert.Equal("NEW", ViewerSearchPathSettings.ReadValue(written, "ShaderDebugInfo"));
        Assert.Equal("x", ViewerSearchPathSettings.ReadValue(written, "ShaderSource"));
        var appended = ViewerSearchPathSettings.WriteValue("[A]\nk=v\n", "ShaderSource", "S");
        Assert.Equal("S", ViewerSearchPathSettings.ReadValue(appended, "ShaderSource"));
        Assert.Equal("v", appended.Split('\n')[1][2..]);
    }

    [Fact]
    public void SearchPathOptionsAreAbsoluteAndLimitedToSourceCorrelationOperations()
    {
        var ok = CommandLine.Parse(["find-source-hotspots", "t.ngfx-gputrace", "--event-ordinal", "42",
            "--shader-stage", "Ray Generation", "--shader-hash", "0x3811f63474ecb26d", "--view", "hlsl",
            "--shader-pdb-path", @"E:\pdb", "--shader-pdb-path", @"E:\pdb2", "--shader-source-path", @"E:\src"]);
        Assert.True(ok.IsSuccess, ok.Error);
        Assert.Equal([@"E:\pdb", @"E:\pdb2"], ok.Command!.ShaderPdbPaths);
        Assert.Equal([@"E:\src"], ok.Command.ShaderSourcePaths);
        Assert.False(CommandLine.Parse(["trace.events", "t.ngfx-gputrace", "--shader-pdb-path", @"E:\pdb"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.range-shaders", "t.ngfx-gputrace", "--event-ordinal", "1",
            "--shader-pdb-path", "relative"]).IsSuccess);
    }
}

/// <summary>
/// Source views of a DXR RayGen once its PDB is loaded (street trace A): the
/// HLSL view concatenates every PDB file, keeps inclusive "Total Samples" in
/// column 4 and self "Samples" in column 5; the DXIL view interleaves the HLSL
/// line above its instructions and repeats their samples there.
/// </summary>
public sealed class HlslSourceProjectionTests
{
    [Fact]
    public void HlslRowsCarryTheirFileAndSelfSamplesClosedToTheView()
    {
        using var inventory = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var key = BridgeProjection.ProjectRangeShaders(inventory.RootElement, null, "0.2.12.71.0", null, null, 0, int.MaxValue)
            .Shaders.Items.First(shader => shader.Key.Stage == "Pixel").Key;
        var selection = BridgeProjection.ResolveShaderSourceSelection(inventory.RootElement,
            null, "0.2.12.71.0", key.Stage, key.Hash!, key.HashOccurrence);
        using var source = Source(inventory, selection);
        var value = BridgeProjection.ProjectShaderSource(source.RootElement, null, "0.2.12.71.0", selection, 0, 100);
        Assert.Equal("available", value.HlslAvailability);
        var hlsl = value.Views.Single(view => view.Kind == "hlsl");
        Assert.Equal(12, hlsl.AttributedSampleCount);
        var dxil = value.Views.Single(view => view.Kind == "dxil");
        Assert.Equal(12, dxil.AttributedSampleCount);

        var lines = value.Rows.Items.Where(row => row.ViewKind == "hlsl" && row.RowKind == "sourceLine" && row.SampleCount > 0).ToArray();
        Assert.Equal([("a.hlsli", 7, 5L, 5L), ("b.hlsl", 3, 7L, 9L)],
            lines.Select(row => (row.SourceFile!, row.LineNumber!.Value, row.SampleCount, row.InclusiveSampleCount!.Value)));
        Assert.Equal(2, value.Rows.Items.Count(row => row.RowKind == "fileHeader"));

        var annotation = value.Rows.Items.Single(row => row.ViewKind == "dxil" && row.RowKind == "correlatedSource");
        Assert.Equal((3, 0L, "notApplicable", 12L), (annotation.LineNumber!.Value, annotation.SampleCount,
            annotation.SampleAvailability, annotation.InclusiveSampleCount!.Value));
        var instruction = value.Rows.Items.Single(row => row.ViewKind == "dxil" && row.LineNumber == 8710);
        Assert.Equal((12L, 3), (instruction.SampleCount, instruction.CorrelatedSourceLine!.Value));

        var hotspots = NsightAnalyzer.Wrappers.SourceHotspotsWrapper.Project(value, "hlsl", 0, 0, 20,
            new(1, value.Rows.ReturnedCount, 0, 0));
        Assert.True(hotspots.IsSuccess);
        Assert.Equal("b.hlsl", hotspots.Value!.Rows.Items[0].SourceFile);
    }

    private static JsonDocument Source(JsonDocument inventory, ShaderSourceSelection selection)
    {
        var root = JsonNode.Parse(inventory.RootElement.GetRawText())!.AsObject();
        var key = selection.Shader;
        root["modelSelectionMatchesTarget"] = true;
        root["comboSelectionMatchesTarget"] = true;
        root["modelSelectionTargetProviderReady"] = true;
        root["targetModelSelection"] = JsonSerializer.SerializeToNode(new { path = new[] { 1, 0 }, cells = new[] { key.Stage, "", key.Name, key.Hash } });
        root["targetModelSelectionParent"] = JsonSerializer.SerializeToNode(new { cells = new[] { "", "", key.Pipeline } });
        root["modelSelector"] = JsonSerializer.SerializeToNode(new
        {
            kind = "match", column = 3, occurrence = selection.SelectorOccurrence, value = key.Hash,
            requiredCells = JsonNode.Parse(BridgeProjection.ShaderSourceRequiredCells(selection)), requiredCellsValid = true,
        });
        root["comboSelectionDerivedShaderName"] = key.Name;
        root["comboSelectionDerivedPipelineName"] = key.Pipeline ?? "";
        root["currentComboSelection"] = JsonSerializer.SerializeToNode(new { text = string.IsNullOrEmpty(key.Pipeline) ? key.Name : $"{key.Pipeline} - {key.Name}" });
        static long[] Vector(long longScoreboard) { var v = new long[17]; v[13] = longScoreboard; return v; }
        object Cell(int column, object? display) => new { column, display };
        object Row(int ordinal, params object[] cells) => new { ordinal, path = new[] { ordinal }, cells };
        var hlsl = new
        {
            @class = "NV::SourceCorrelation::SourceModel", parentId = "p",
            attachedViews = new object[] { new { viewClass = "NV::UI::TableView", viewObjectName = ".HLSL.FrozenTableView", visible = true } },
            export = new
            {
                totalCountExact = true, truncated = false, returnedCount = 5, totalCount = 5,
                headers = new object[] { new { column = 4, display = "Total Samples" }, new { column = 5, display = "Samples" } },
                nodes = new object[]
                {
                    Row(0, Cell(0, ""), Cell(2, ""), Cell(3, "a.hlsli"), Cell(4, null), Cell(5, null)),
                    Row(1, Cell(0, "7"), Cell(2, "     7"), Cell(3, "x = y;"), Cell(4, Vector(5)), Cell(5, Vector(5))),
                    Row(2, Cell(0, ""), Cell(2, ""), Cell(3, "b.hlsl"), Cell(4, null), Cell(5, null)),
                    Row(3, Cell(0, "3"), Cell(2, "     3"), Cell(3, "if (a) {"), Cell(4, Vector(9)), Cell(5, Vector(7))),
                    Row(4, Cell(0, "4"), Cell(2, "     4"), Cell(3, "}"), Cell(4, ""), Cell(5, "")),
                },
            },
        };
        var dxil = new
        {
            @class = "NV::SourceCorrelation::SourceModel", parentId = "p",
            attachedViews = new object[] { new { viewClass = "NV::UI::TableView", viewObjectName = ".DXIL.FrozenTableView", visible = true } },
            export = new
            {
                totalCountExact = true, truncated = false, returnedCount = 3, totalCount = 3,
                headers = new object[] { new { column = 4, display = "Samples" } },
                nodes = new object[]
                {
                    Row(0, Cell(0, ""), Cell(2, ""), Cell(3, $"dxil ({key.Hash![2..]})"), Cell(4, null)),
                    Row(1, Cell(0, ""), Cell(2, "       3"), Cell(3, "if (a) {"), Cell(4, Vector(12))),
                    Row(2, Cell(0, "8710"), Cell(2, "        8710"), Cell(3, "  %7299 = icmp eq i32 %7297, %7298"), Cell(4, Vector(12))),
                },
            },
        };
        root["models"] = JsonSerializer.SerializeToNode(new object[] { hlsl, dxil });
        return JsonDocument.Parse(root.ToJsonString());
    }
}

public sealed class RtLiveStateWithPdbTests
{
    [Fact]
    public void PdbLoadedRowsUseIlLocationForIdentityAndKeepInlineFrames()
    {
        using var inventory = RayTracingShaderTests.Inventory();
        var shader = BridgeProjection.ResolveRtLiveStateShader(
            inventory.RootElement, null, "0.2.12.71.0", "Ray Generation", "0x3811f63474ecb26d", 0);
        var root = JsonNode.Parse(inventory.RootElement.GetRawText())!.AsObject();
        root["panelActivationMatches"] = true;
        object Node(int depth, int[] path, int children, string name, string location, string il, long? bytes, string preview) => new
        {
            depth, path, childCount = children, ordinal = 0,
            cells = new object?[]
            {
                new { column = 0, display = name },
                new { column = 1, display = location, tooltip = "E:/src/" + location },
                new { column = 2, display = bytes }, new { column = 3, display = bytes is null ? null : (long?)1 },
                new { column = 4, display = bytes is null ? null : Array.Empty<long>() },
                new { column = 6, display = preview },
                new { column = 7, display = il },
            },
        };
        var rows = new[]
        {
            Node(0, [0], 1, "Callsite #0 in RayGen", "Pathtracer.hlsl:475", "dxil (aacfa17a8d1c55d1):4120", 6, "TraceRay(...)"),
            Node(1, [0, 0], 0, "Calling Context #0", "Pathtracer.hlsl:475", "dxil (aacfa17a8d1c55d1):4120", 6, "TraceRay(...)"),
            Node(0, [1], 1, "Callsite #0 in RayGen", "Pathtracer.hlsl:475", "dxil (3811f63474ecb26d):3506", 5, "TraceRay(...)"),
            Node(1, [1, 0], 2, "Calling Context #0", "Pathtracer.hlsl:475", "dxil (3811f63474ecb26d):3506", 5, "TraceRay(...)"),
            Node(2, [1, 0, 0], 0, "", "\u2196 [0] - Pathtracer.hlsl:1196", "", null, "CastShadowRay(...);"),
            Node(2, [1, 0, 1], 1, "Live Value #0", "Pathtracer.hlsl:981", "dxil (3811f63474ecb26d):1416", 1, "if (m)"),
            Node(3, [1, 0, 1, 0], 0, "", "\u2196 [0] - SharcLoop.h:610", "", null, "}"),
        };
        root["models"] = JsonSerializer.SerializeToNode(new object[]
        {
            new
            {
                @class = "NV::ShaderProfiler::UI::TraceRayLiveStateItemTreeModel",
                export = new
                {
                    totalCountExact = true, truncated = false, returnedCount = rows.Length, totalCount = rows.Length,
                    headers = new object[]
                    {
                        new { column = 0, display = "Name" }, new { column = 1, display = "Source Location" },
                        new { column = 2, display = "Live State Bytes" }, new { column = 3, display = "Live State Values" },
                        new { column = 4, display = "Dependency-Attributed Samples" }, new { column = 6, display = "Source Preview" },
                        new { column = 7, display = "IL Location" },
                    },
                    nodes = rows,
                },
            },
        });
        using var live = JsonDocument.Parse(root.ToJsonString());
        var value = BridgeProjection.ProjectRtLiveState(live.RootElement, null, "0.2.12.71.0", shader, 0, 20);
        var site = Assert.Single(value.CallSites.Items);
        Assert.Equal((0, "Pathtracer.hlsl", 475, "dxil (3811f63474ecb26d)", 3506),
            (site.CallSiteIndex!.Value, site.Location.File, site.Location.Line!.Value, site.IlLocation!.File, site.IlLocation.Line!.Value));
        var context = Assert.Single(site.CallingContexts);
        var frame = Assert.Single(context.InlineFrames!);
        Assert.Equal((0, "Pathtracer.hlsl", 1196, "E:/src/\u2196 [0] - Pathtracer.hlsl:1196"),
            (frame.FrameIndex, frame.Location.File, frame.Location.Line!.Value, frame.Location.Path));
        var liveValue = Assert.Single(context.LiveValues);
        Assert.Equal(("SharcLoop.h", 610), (liveValue.InlineFrames![0].Location.File, liveValue.InlineFrames[0].Location.Line!.Value));
    }
}
