using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class CaptureMetadataTests
{
    [Fact]
    public void CaptureProducerAndSettingsRemainDistinctFromDecoder()
    {
        using var fixture = FixtureBridge.Load("capture-metadata.json");
        var page = ViewerCaptureMetadataReader.ProjectExport(fixture.RootElement.GetProperty("export"), 0, 500);
        Assert.Equal(42, page.TotalCount);
        Assert.Equal("NVIDIA GeForce RTX 5070", page.Items.Single(f => f.Name == "Device Name").Value);
        Assert.Equal("Unaltered", page.Items.Single(f => f.Name == "GPU Clocks").Value);
        var producer = page.Items.Single(f => f.Name == "Product Version");
        Assert.Equal("2026.1.0.0 (build 37556978) (public-release)", producer.Value);
        Assert.NotEqual(fixture.RootElement.GetProperty("oracle").GetProperty("decoderVersion").GetString(), producer.Value);
        Assert.Equal("Session", producer.SectionPath.Single().Name);
        Assert.Equal(15, producer.SourceOrdinal);
        var text = JsonSerializer.Serialize(page);
        Assert.DoesNotContain("QTreeModel", text);
        Assert.DoesNotContain("modelClass", text);
    }

    [Fact]
    public void PagesCloseExactlyWithoutDroppingRepeatedFields()
    {
        using var fixture = FixtureBridge.Load("capture-metadata.json");
        var export = fixture.RootElement.GetProperty("export");
        var whole = ViewerCaptureMetadataReader.ProjectExport(export, 0, 500);
        var first = ViewerCaptureMetadataReader.ProjectExport(export, 0, 20);
        var second = ViewerCaptureMetadataReader.ProjectExport(export, first.NextCursor!.Value, 20);
        var last = ViewerCaptureMetadataReader.ProjectExport(export, second.NextCursor!.Value, 20);
        Assert.Equal(2, last.ReturnedCount);
        Assert.Null(last.NextCursor);
        Assert.False(last.Truncated);
        Assert.Equal(JsonSerializer.Serialize(whole.Items),
            JsonSerializer.Serialize(first.Items.Concat(second.Items).Concat(last.Items)));
        var beyond = ViewerCaptureMetadataReader.ProjectExport(export, int.MaxValue, 20);
        Assert.Equal(42, beyond.TotalCount);
        Assert.Empty(beyond.Items);
        Assert.Null(beyond.NextCursor);
    }

    [Fact]
    public void DuplicateSectionAndFieldNamesKeepTheirOccurrences()
    {
        var export = ExportNode();
        var nodes = export["nodes"]!.AsArray();
        nodes[20]!["cells"]![0]!["display"] = "Session";
        nodes[8]!["cells"]![0]!["display"] = "Device Name";
        using var document = JsonDocument.Parse(export.ToJsonString());
        var page = ViewerCaptureMetadataReader.ProjectExport(document.RootElement, 0, 500);
        var duplicates = page.Items.Where(f => f.Name == "Device Name").ToArray();
        Assert.Equal([0, 1], duplicates.Select(f => f.Occurrence));
        Assert.Equal([7, 8], duplicates.Select(f => f.SourceOrdinal));
        Assert.Equal(1, page.Items.Single(f => f.Name == "GPU Clocks").SectionPath.Single().Occurrence);
        Assert.Equal(0, page.Items.Single(f => f.Name == "Product Version").SectionPath.Single().Occurrence);
    }

    [Fact]
    public void NullEmptyAndZeroRemainDifferentFacts()
    {
        var export = ExportNode();
        var nodes = export["nodes"]!.AsArray();
        nodes[7]!["cells"]![1]!["display"] = null;
        nodes[8]!["cells"]![1]!["display"] = "";
        nodes[9]!["cells"]![1]!["display"] = "0";
        using var document = JsonDocument.Parse(export.ToJsonString());
        var page = ViewerCaptureMetadataReader.ProjectExport(document.RootElement, 0, 500);
        Assert.Equal("absent", page.Items.Single(f => f.SourceOrdinal == 7).Availability);
        Assert.Equal("empty", page.Items.Single(f => f.SourceOrdinal == 8).Availability);
        var zero = page.Items.Single(f => f.SourceOrdinal == 9);
        Assert.Equal("available", zero.Availability);
        Assert.Equal("0", zero.Value);
    }

    [Theory]
    [InlineData("truncated")]
    [InlineData("hasMore")]
    [InlineData("totalCountExact")]
    [InlineData("totalCount")]
    [InlineData("childCount")]
    [InlineData("ordinal")]
    public void IncompleteOrMalformedExportsCannotBecomeSuccessfulMetadata(string fault)
    {
        var export = ExportNode();
        switch (fault)
        {
            case "totalCountExact": export[fault] = false; break;
            case "totalCount": export[fault] = 48; break;
            case "childCount": export["nodes"]![0]![fault] = 6; break;
            case "ordinal": export["nodes"]![1]![fault] = 0; break;
            default: export[fault] = true; break;
        }
        using var document = JsonDocument.Parse(export.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => ViewerCaptureMetadataReader.ProjectExport(document.RootElement, 0, 20));
    }

    [Fact]
    public void InterleavedPreviouslyClosedSectionsAreRejected()
    {
        var export = ExportNode();
        var nodes = export["nodes"]!.AsArray();
        int[] order = [0, 6, 7, 1, 2, 3, 4, 5, .. Enumerable.Range(8, nodes.Count - 8)];
        var reordered = order.Select(index => nodes[index]!.DeepClone()).ToArray();
        for (var index = 0; index < reordered.Length; index++) reordered[index]["ordinal"] = index;
        export["nodes"] = new JsonArray(reordered);
        using var document = JsonDocument.Parse(export.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => ViewerCaptureMetadataReader.ProjectExport(document.RootElement, 0, 20));
    }

    [Fact]
    public void MetadataIsWholeTraceAndDoesNotAcceptMutableSelectionControls()
    {
        var parsed = CommandLine.Parse(["trace.metadata", "capture.ngfx-gputrace", "--cursor", "20", "--limit", "10"]);
        Assert.True(parsed.IsSuccess, parsed.Error);
        Assert.False(CommandLine.Parse(["trace.metadata", "capture.ngfx-gputrace", "--event-ordinal", "1"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.metadata", "capture.ngfx-gputrace", "--model-class", "QTreeModel"]).IsSuccess);
    }

    private static JsonObject ExportNode()
    {
        using var fixture = FixtureBridge.Load("capture-metadata.json");
        return JsonNode.Parse(fixture.RootElement.GetProperty("export").GetRawText())!.AsObject();
    }
}
