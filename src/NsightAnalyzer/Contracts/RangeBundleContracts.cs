namespace NsightAnalyzer.Contracts;

internal sealed record RangeBundle(
    RangeMetricsValue? Metrics,
    RangeShadersValue? Shaders,
    FactProvenance Provenance);
