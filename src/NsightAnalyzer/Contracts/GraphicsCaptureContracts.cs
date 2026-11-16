namespace NsightAnalyzer.Contracts;

public sealed record CaptureArtifactInfo(
    string FileName,
    long ByteLength,
    DateTime LastWriteTimeUtc,
    string IdentityMode,
    string ArtifactIdentity,
    string? Sha256);

public sealed record CaptureReplayDecoderInfo(
    string Adapter,
    string SupportLevel,
    string ProductVersion,
    string ProductBuild,
    string ProductSku,
    string CompatibilityProfile,
    string SourceSchema);

public sealed record CaptureProducerInfo(
    string NsightVersion,
    string NsightBuild,
    string OperatingSystem,
    string PrimaryGpu,
    string DriverVendor,
    string DriverVersion);

public sealed record CaptureInfoValue(
    CaptureArtifactInfo Capture,
    CaptureReplayDecoderInfo Decoder,
    CaptureProducerInfo Producer,
    string CaptureUuid,
    int CapturedFrame,
    string PrimaryApi,
    IReadOnlyList<string> GraphicsApis,
    string ProcessName,
    string RequestTime,
    string Resolution,
    bool NonPortable,
    bool HasUnsupportedOperation,
    IReadOnlyList<string> AtomicFactFamilies);

public sealed record CaptureEventFact(
    int SourceOrdinal,
    int EventIndex,
    string FunctionName,
    int ThreadIndex,
    long? SequenceId,
    string SequenceIdAvailability);

public sealed record CaptureEventsValue(Page<CaptureEventFact> Events);

public sealed record CaptureObjectTypeCount(
    int SourceOrdinal,
    string Api,
    string TypeName,
    int Count);

public sealed record CaptureObjectFact(
    int SourceOrdinal,
    long Uid,
    int UidOccurrence,
    string Api,
    string TypeName,
    string ObjectName,
    ulong AccessFlags);

public sealed record CaptureObjectsValue(
    IReadOnlyList<CaptureObjectTypeCount> TypeCatalog,
    Page<CaptureObjectFact> Objects);

public sealed record CaptureEventKey(
    int PreorderOrdinal,
    IReadOnlyList<int> TreePath,
    int StartEventIndex,
    int EndEventIndex,
    string Name);

public sealed record CaptureEventOutlineFact(
    CaptureEventKey Key,
    int Depth,
    int ChildCount,
    string Kind,
    string? Object,
    string ObjectAvailability);

public sealed record CaptureEventOutlineValue(
    Page<CaptureEventOutlineFact> Events);

public sealed record CaptureEventParameterFact(
    IReadOnlyList<string> Path,
    string Name,
    object? Value,
    string ValueKind,
    string? DeclaredType,
    int Depth);

public sealed record CaptureEventParametersValue(
    CaptureEventKey Scope,
    string Command,
    IReadOnlyList<CaptureEventParameterFact> Parameters);

public sealed record CaptureFactAvailability(
    string Name,
    string Availability);

public sealed record CaptureEventTableColumnFact(
    int ColumnIndex,
    string Name,
    int NameOccurrence);

public sealed record CaptureEventFactTable(
    int SourceOrdinal,
    string Name,
    string Context,
    int RowCount,
    IReadOnlyList<CaptureEventTableColumnFact> Columns);

public sealed record CaptureEventFieldFact(
    int ColumnIndex,
    string Name,
    int NameOccurrence,
    object? Value,
    string ValueKind,
    string Availability);

public sealed record CaptureEventStructuredRowFact(
    int SourceOrdinal,
    int TableSourceOrdinal,
    string TableName,
    string Context,
    int RowOrdinal,
    IReadOnlyList<int> TreePath,
    int Depth,
    IReadOnlyList<CaptureEventFieldFact> Fields);

public sealed record CaptureEventTablesValue(
    CaptureEventKey Scope,
    string Family,
    IReadOnlyList<CaptureFactAvailability> Availability,
    IReadOnlyList<CaptureEventFactTable> Tables,
    Page<CaptureEventStructuredRowFact> Rows);

public sealed record CaptureObjectPropertyFact(
    int SourceOrdinal,
    IReadOnlyList<string> Path,
    string Name,
    object? Value,
    string ValueKind,
    string Availability,
    int Depth);

public sealed record CaptureObjectUsageFact(
    int SourceOrdinal,
    int EventIndex,
    string Usage,
    string Description);

public sealed record CaptureObjectDetailsValue(
    CaptureObjectFact Object,
    IReadOnlyList<CaptureObjectPropertyFact> Properties,
    Page<CaptureObjectUsageFact> Usages,
    string RelationsAvailability);

public sealed record CaptureLocalArtifactInfo(
    string Path,
    string Format,
    string MimeType,
    long ByteLength,
    string Sha256,
    int Width,
    int Height,
    bool Retained);

public sealed record CaptureLiveTargetExportValue(
    CaptureEventKey Scope,
    int TargetOrdinal,
    string TargetName,
    CaptureLocalArtifactInfo Export,
    string ReplayLifecycle);

public sealed record CaptureLivePixelChannelFact(
    int SourceOrdinal,
    string Channel,
    decimal? RawValue,
    string? RawText,
    string RawAvailability,
    decimal? PostProcessedValue,
    string? PostProcessedText,
    string PostProcessedAvailability);

public sealed record CaptureLiveTargetPixelValue(
    CaptureEventKey Scope,
    int TargetOrdinal,
    string TargetName,
    int X,
    int Y,
    int Width,
    int Height,
    IReadOnlyList<CaptureLivePixelChannelFact> Channels,
    string PixelHistoryAvailability,
    string ReplayLifecycle);
