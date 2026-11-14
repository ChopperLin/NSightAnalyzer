namespace NsightAnalyzer.Contracts;

public sealed record TimelineClock(string Unit, string OriginTimestampNs, string EndTimestampNs, long DurationNs, bool DisplayClipsEnd);

public sealed record TimelineMetricFact(string Key, int SourceOrdinal, int RowOrdinal, int SeriesOrdinal,
    string RowLabel, string DisplayName, string MetricSuffix, string Unit, string Availability, int SampleCount);

public sealed record TimelineSampleFact(int SourceOrdinal, string TimestampNs, long RelativeTimeNs,
    long DisplayTimeNs, bool Clipped, double? Value, string Availability, bool DisplayValid);

public sealed record ContextIntervalFact(string Key, int SourceOrdinal, string Label, long StartNs,
    long EndNs, long DurationNs, bool IsCapturedContext, string ContextIdentityAvailability, string CollectionOrigin,
    bool ExtendsBeyondCapture);

public sealed record SyncObjectFact(int SourceOrdinal, string Key, int TypeCode, string TypeName, string Value);

public sealed record QueueSyncEventFact(string Key, int SourceOrdinal, string Kind, int QueueIndex,
    string Label, IReadOnlyList<SyncObjectFact> Objects, string? StartTimestampNs, string EndTimestampNs,
    long? StartNs, long ViewerIntervalEndNs, bool IntersectsCapture, string TimeSemantics, string StartAvailability);

public sealed record TimelineMetricsValue(TraceArtifactInfo Trace, string Scope, TimelineClock Clock,
    Page<TimelineMetricFact> Metrics);
public sealed record TimelineSamplesValue(TraceArtifactInfo Trace, string Scope, TimelineClock Clock,
    TimelineMetricFact Metric, Page<TimelineSampleFact> Samples);
public sealed record ContextIntervalsValue(TraceArtifactInfo Trace, string Scope, TimelineClock Clock,
    Page<ContextIntervalFact> Intervals);
public sealed record QueueSyncEventsValue(TraceArtifactInfo Trace, string Scope, TimelineClock Clock,
    Page<QueueSyncEventFact> Events);

public sealed record QueueObjectMatch(SyncObjectFact Object, string State, IReadOnlyList<string> SignalKeys);
public sealed record QueueSignalMatch(QueueSyncEventFact Signal, long? IntervalStartToSignalNs);
public sealed record QueueWaitMatch(QueueSyncEventFact Wait, string State,
    IReadOnlyList<QueueObjectMatch> Objects, IReadOnlyList<QueueSignalMatch> Signals);
public sealed record QueueWaitMatchesValue(TraceArtifactInfo Trace, string Scope, TimelineClock Clock,
    string MatchBasis, int ScannedEvents, Page<QueueWaitMatch> Waits);
