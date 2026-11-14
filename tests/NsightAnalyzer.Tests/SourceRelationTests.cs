using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class SourceRelationTests
{
    private static readonly ShaderSourceSelection Selection = new(
        new(1773, [0, 2, 12, 71, 0], "1606 - 2474", "Pass Fixture"),
        new(0, [1, 0], "Pixel", "Shader Fixture", "0x7341f3e5e9d1460b", 0, "Pipeline Fixture"),
        0, "Pipeline Fixture - Shader Fixture", 0, [], 9);

    [Fact]
    public void FrozenLineHasExactProducerLocationsAndSeparateSampleBases()
    {
        using var fixture = FixtureBridge.Load("source-relations-line252.json");
        var value = Project(fixture.RootElement);
        Assert.Equal(969, value.Self.SampleCount);
        Assert.Equal(1922, value.Inputs.SampleCount);
        Assert.Equal(2, value.Inputs.InstructionCount);
        Assert.Equal("empty", value.Outputs.Availability);
        Assert.Equal(7, value.Rows.TotalCount);
        var inputs = value.Rows.Items.Where(row => row.Kind == "inputDependency" && row.RowKind == "location").ToArray();
        Assert.Equal(new int?[] { 239, 244 }, inputs.Select(row => row.RelatedLine));
        Assert.All(inputs, row =>
        {
            Assert.Equal(961, row.SampleCount);
            Assert.Equal("dependencyAttributedSamples", row.SampleBasis);
            Assert.Equal("TEX", row.Category.Pipe);
            Assert.Equal(Selection.Shader.Hash, row.RelatedShaderHash);
        });
    }

    [Fact]
    public void PagingClosesTheCompleteStableCollection()
    {
        using var fixture = FixtureBridge.Load("source-relations-line252.json");
        var all = Project(fixture.RootElement);
        var first = Project(fixture.RootElement, 0, 3);
        var second = Project(fixture.RootElement, 3, 3);
        var third = Project(fixture.RootElement, 6, 3);
        Assert.Equal(3, first.Rows.NextCursor);
        Assert.Equal(6, second.Rows.NextCursor);
        Assert.Null(third.Rows.NextCursor);
        Assert.Equal(JsonSerializer.Serialize(all.Rows.Items),
            JsonSerializer.Serialize(first.Rows.Items.Concat(second.Rows.Items).Concat(third.Rows.Items)));
    }

    [Fact]
    public void ProducerAndConsumerInstructionTotalsKeepTheirOwnMeaning()
    {
        using var fixture = FixtureBridge.Load("source-relations-line239.json");
        var value = BridgeProjection.ProjectSourceRelations(fixture.RootElement, 1773, null, Selection, 239, 0, 100);
        Assert.Equal(15, value.Self.SampleCount);
        Assert.Equal("empty", value.Inputs.Availability);
        Assert.Equal(965, value.Outputs.SampleCount);
        Assert.Equal(2, value.Outputs.InstructionCount);
        var consumers = value.Rows.Items.Where(row => row.Kind == "outputStallLocation" && row.RowKind == "location").ToArray();
        Assert.Equal(new int?[] { 244, 252, 271 }, consumers.Select(row => row.RelatedLine).Order());
        Assert.Equal(3, consumers.Sum(row => row.InstructionCount));
        Assert.All(consumers, row => Assert.NotEmpty(row.InstructionMix!));
    }

    [Theory]
    [InlineData("sourceLineProviderMatches")]
    [InlineData("sourceLineSelectionMatches")]
    [InlineData("sourceLineInstructionPanelMatches")]
    [InlineData("sourceLineAllLocationsRequested")]
    [InlineData("sourceLineSummaryMatches")]
    public void MissingScopeOrReadinessProofIsRejected(string field)
    {
        using var fixture = FixtureBridge.Load("source-relations-line252.json");
        var root = JsonNode.Parse(fixture.RootElement.GetRawText())!.AsObject();
        root.Remove(field);
        using var invalid = JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => Project(invalid.RootElement));
    }

    [Theory]
    [InlineData("wrongLine")]
    [InlineData("wrongProvider")]
    [InlineData("missingTable")]
    [InlineData("summaryMismatch")]
    [InlineData("missingChild")]
    public void StaleMissingOrIncompleteRelationsCannotBecomeSuccessfulFacts(string fault)
    {
        using var fixture = FixtureBridge.Load("source-relations-line252.json");
        var root = JsonNode.Parse(fixture.RootElement.GetRawText())!;
        var models = root["models"]!.AsArray();
        var input = models.Single(m => m!["attachedViews"]!.AsArray().Any(v => v!["viewObjectName"]!.GetValue<string>() == "InputDependenciesTable"))!;
        switch (fault)
        {
            case "wrongLine": root["sourceLineRequested"] = 211; break;
            case "wrongProvider": root["sourceLineProviderLabel"] = "dxil (0000000000000000)"; break;
            case "missingTable": models.Remove(input); break;
            case "summaryMismatch": input["export"]!["nodes"]![0]!["cells"]![3]!["display"] = 1921; break;
            case "missingChild": input["export"]!["nodes"]![0]!["childCount"] = 3; break;
        }
        using var invalid = JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => Project(invalid.RootElement));
    }

    [Fact]
    public void CliRequiresExactLineAndShaderScope()
    {
        string[] args = ["trace.shader-source-relations", "fixture.ngfx-gputrace", "--event-ordinal", "1773",
            "--shader-stage", "Pixel", "--shader-hash", "0xc7096045a5804ec3", "--source-line", "252"];
        Assert.True(CommandLine.Parse(args).IsSuccess);
        Assert.False(CommandLine.Parse(args[..^2]).IsSuccess);
        Assert.False(CommandLine.Parse([.. args[..^1], "0"]).IsSuccess);
        Assert.False(CommandLine.Parse(["trace.events", "fixture.ngfx-gputrace", "--source-line", "252"]).IsSuccess);
    }

    private static SourceInstructionRelationsValue Project(JsonElement root, int cursor = 0, int limit = 100) =>
        BridgeProjection.ProjectSourceRelations(root, 1773, null, Selection, 252, cursor, limit);
}
