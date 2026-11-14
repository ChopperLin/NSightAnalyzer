namespace NsightAnalyzer.Contracts;

public sealed record CaptureMetadataSection(string Name, int Occurrence);

public sealed record CaptureMetadataField(
    IReadOnlyList<CaptureMetadataSection> SectionPath,
    string Name,
    int Occurrence,
    int SourceOrdinal,
    string? Value,
    string Availability);

// These are capture-time report facts. The current decoder is identified
// separately by the result provenance, even when the producer was older.
public sealed record CaptureMetadataValue(
    TraceArtifactInfo Trace,
    string Scope,
    Page<CaptureMetadataField> Fields);
