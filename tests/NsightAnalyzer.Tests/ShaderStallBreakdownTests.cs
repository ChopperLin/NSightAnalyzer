using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using NsightAnalyzer.Cli;
using NsightAnalyzer.Contracts;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class ShaderStallBreakdownTests
{
    private const string Hash = "0xf06cd374d7e916c7";

    [Fact]
    public void FrozenShaderRetainsAllBucketsIncludingObservedZeros()
    {
        using var fixture = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var shader = Shader(fixture.RootElement);
        var breakdown = Assert.IsType<ShaderStallBreakdownFact>(shader.StallBreakdown);
        Assert.Equal("available", breakdown.Availability);
        Assert.Equal(Enumerable.Range(0, 17), breakdown.Buckets.Select(x => x.SourceOrdinal));
        Assert.Equal(new long[] { 35, 0, 0, 0, 0, 21, 0, 3, 0, 26, 0, 0, 0, 14, 0, 0, 3 },
            breakdown.Buckets.Select(x => x.SampleCount));
        Assert.Equal("Thread Barrier", breakdown.Buckets[2].Reason);
        Assert.Equal("Long Scoreboard", breakdown.Buckets[13].Reason);
        Assert.Equal("Miscellaneous", breakdown.Buckets[16].Reason);
        Assert.Equal(shader.SampleCount, breakdown.Buckets.Sum(x => x.SampleCount));
        Assert.Equal(3, shader.TopStalls.Count);
    }

    [Theory]
    [InlineData("[]", "empty", 0)]
    [InlineData("0", "unavailable", 0)]
    [InlineData("5", "unavailable", 5)]
    [InlineData("[0]", "unknown", 0)]
    [InlineData("[1,2]", "unknown", 3)]
    [InlineData("[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]", "unknown", 0)]
    public void AnEmptyVectorOrScalarDoesNotInventAZeroDistribution(string value, string availability, long total)
    {
        using var fixture = WithSamples(value);
        var shader = Shader(fixture.RootElement);
        Assert.Equal(total, shader.SampleCount);
        Assert.Equal(availability, shader.StallBreakdown!.Availability);
        Assert.Empty(shader.StallBreakdown.Buckets);
    }

    [Fact]
    public void SeventeenObservedZerosAreAvailableData()
    {
        using var fixture = WithSamples("[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]");
        var shader = Shader(fixture.RootElement);
        Assert.Equal("available", shader.StallBreakdown!.Availability);
        Assert.Equal(17, shader.StallBreakdown.Buckets.Count);
        Assert.All(shader.StallBreakdown.Buckets, bucket => Assert.Equal(0, bucket.SampleCount));
    }

    [Fact]
    public void NegativeSamplesCannotBecomeNamedBuckets()
    {
        using var fixture = WithSamples("[0,0,0,0,0,0,0,0,0,0,0,0,0,-1,0,0,0]");
        Assert.Throws<BridgeSchemaException>(() => Shader(fixture.RootElement));
    }

    [Fact]
    public void MissingSamplesStayAnExplicitFailure()
    {
        using var fixture = WithSamples("null");
        Assert.Throws<BridgeFactUnavailableException>(() => Shader(fixture.RootElement));
    }

    [Fact]
    public void CompleteDistributionIsAvailableInDetailAndFocusedProfiles()
    {
        using var fixture = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var value = BridgeProjection.ProjectRangeShaders(fixture.RootElement, null, "0.2.12.71.0", Hash, 0, 0, 1);
        var detailed = AgentResponseProjection.Apply(OperationResult.Success(value), true);
        Assert.NotNull(Assert.IsType<RangeShadersValue>(detailed.Value).Shaders.Items[0].StallBreakdown);
        var shader = value.Shaders.Items[0];
        var profile = BridgeProjection.ProjectShaderProfile(fixture.RootElement, null, "0.2.12.71.0", shader.Key.Stage, Hash, 0);
        Assert.Equal(17, profile.Shader.StallBreakdown!.Buckets.Count);
    }

    private static RangeShaderFact Shader(JsonElement root) =>
        BridgeProjection.ProjectRangeShaders(root, null, "0.2.12.71.0", Hash, 0, 0, 1).Shaders.Items.Single();

    private static JsonDocument WithSamples(string value)
    {
        using var fixture = FixtureBridge.Load("range-shaders-gbufferpass.json");
        var root = JsonNode.Parse(fixture.RootElement.GetRawText())!;
        var model = root["models"]!.AsArray().Single(x => x!["class"]!.GetValue<string>().EndsWith("SampleItemTreeModel"))!;
        var row = model["export"]!["nodes"]!.AsArray().Single(n => n!["ordinal"]!.GetValue<int>() == 172)!;
        row["cells"]!.AsArray().Single(c => c!["column"]!.GetValue<int>() == 6)!["display"] = JsonNode.Parse(value);
        return JsonDocument.Parse(root.ToJsonString());
    }
}
