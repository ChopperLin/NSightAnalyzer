using System.Text.Json;
using System.Text.Json.Nodes;
using NsightAnalyzer.Adapters.NsightViewer2026_2;
using Xunit;

namespace NsightAnalyzer.Tests;

public sealed class InstructionMixInitializationTests
{
    [Fact]
    public void RealWholeRangeResetAndRefreshIsAccepted()
    {
        using var evidence = FixtureBridge.Load("range-instruction-initialization.json");
        ViewerInstructionMixReader.VerifyInitialization(evidence.RootElement);
    }

    [Theory]
    [InlineData("invokeScheduled")]
    [InlineData("invokeStarted")]
    [InlineData("invokeCompleted")]
    [InlineData("invokeSucceeded")]
    [InlineData("invokeMethod")]
    [InlineData("invokeMethodSignature")]
    [InlineData("invokeTargetCandidateCount")]
    [InlineData("invokeTarget")]
    [InlineData("rangeInstructionInitialized")]
    [InlineData("rangeInstructionSelectionCleared")]
    [InlineData("rangeInstructionSummaryCount")]
    [InlineData("rangeInstructionTimelineMatches")]
    public void MissingRefreshEvidenceCannotValidateAnAlreadyPopulatedModel(string field)
    {
        using var evidence = FixtureBridge.Load("range-instruction-initialization.json");
        var root = JsonNode.Parse(evidence.RootElement.GetRawText())!.AsObject();
        root.Remove(field);
        using var missing = JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => ViewerInstructionMixReader.VerifyInitialization(missing.RootElement));
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("ambiguous")]
    [InlineData("countType")]
    [InlineData("wrongProvider")]
    [InlineData("pointerSignature")]
    [InlineData("staleShaderSelection")]
    [InlineData("resetIncomplete")]
    [InlineData("ambiguousSummary")]
    [InlineData("sourceContext")]
    public void FailedOrDifferentRefreshIsRejected(string fault)
    {
        using var evidence = FixtureBridge.Load("range-instruction-initialization.json");
        var root = JsonNode.Parse(evidence.RootElement.GetRawText())!;
        switch (fault)
        {
            case "failed": root["invokeSucceeded"] = false; break;
            case "ambiguous": root["invokeTargetCandidateCount"] = 2; break;
            case "countType": root["invokeTargetCandidateCount"] = "1"; break;
            case "wrongProvider": root["invokeTarget"]!["class"] = "OtherProvider"; break;
            case "pointerSignature": root["invokeMethodSignature"] = "SelectionChanged(void*)"; break;
            case "staleShaderSelection": root["rangeInstructionSelectionCleared"] = false; break;
            case "resetIncomplete": root["rangeInstructionInitialized"] = false; break;
            case "ambiguousSummary": root["rangeInstructionSummaryCount"] = 2; break;
            case "sourceContext": root["rangeInstructionTimelineMatches"] = false; break;
        }
        using var invalid = JsonDocument.Parse(root.ToJsonString());
        Assert.Throws<BridgeSchemaException>(() => ViewerInstructionMixReader.VerifyInitialization(invalid.RootElement));
    }
}
