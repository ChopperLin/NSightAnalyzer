namespace NsightAnalyzer.Contracts;

public sealed record SourceRelationCategory(string Pipe, string Family, string? Operation, int Occurrence);

public sealed record SourceInstructionRelationFact(
    string Kind,
    string RowKind,
    int SourceOrdinal,
    SourceRelationCategory Category,
    string? Location,
    string? RelatedShaderHash,
    int? RelatedLine,
    string SampleBasis,
    long SampleCount,
    long InstructionCount,
    IReadOnlyList<ShaderInstructionCategoryFact>? InstructionMix,
    ShaderStallBreakdownFact? StallBreakdown);

public sealed record SourceRelationSummary(string Availability, int CategoryCount, int LocationCount,
    long SampleCount, long InstructionCount);

public sealed record SourceInstructionRelationsValue(
    EventKey Scope,
    ShaderKey Shader,
    string View,
    int Line,
    SourceRelationSummary Self,
    SourceRelationSummary Inputs,
    SourceRelationSummary Outputs,
    string SourceLocationsMode,
    Page<SourceInstructionRelationFact> Rows);
