using NsightAnalyzer.Contracts;
using NsightAnalyzer.Operations;

namespace NsightAnalyzer.Wrappers;

// Exact joins of reported identities, values and decoded end boundaries.
// No nearest-time heuristic, inferred fence ordering, diagnosis or priority.
internal static class MatchQueueSynchronizationWrapper
{
    public static async Task<OperationResult> ExecuteAsync(string trace, string? viewer, int timeout, int cursor, int limit)
    {
        if (cursor < 0 || limit is < 1 or > ContractLimits.MaximumPageLimit)
            return OperationResult.Failure(ErrorCategory.InvalidInput, "wrapper.sync_page_invalid", "Invalid synchronization page.");
        var deadline = new WrapperDeadline(timeout);
        var events = new List<QueueSyncEventFact>();
        var provenance = new List<FactProvenance>();
        var warnings = new List<OperationWarning>();
        QueueSyncEventsValue? first = null;
        var offset = 0;
        while (true)
        {
            if (!deadline.TryGetRemainingMilliseconds(out var remaining))
                return OperationResult.Failure(ErrorCategory.Timeout, "wrapper.timeout", "Synchronization scan exhausted its deadline.");
            var result = await TraceQueueSyncEventsOperation.ExecuteAsync(trace, viewer, remaining, offset, 10000);
            if (!result.IsSuccess) return result;
            var page = (QueueSyncEventsValue)result.Value!;
            first ??= page;
            if (page.Trace != first.Trace || page.Clock != first.Clock || page.Events.TotalCount != first.Events.TotalCount ||
                page.Events.TotalCount > 100000 || page.Events.Cursor != offset)
                return OperationResult.Failure(ErrorCategory.Unavailable, "wrapper.sync_snapshot_changed", "Synchronization pages do not share one bounded snapshot.");
            foreach (var source in result.Provenance ?? [])
            {
                if (provenance.Count > 0 && !WrapperSupport.SameDecoder(provenance[0], source))
                    return OperationResult.Failure(ErrorCategory.AdapterMismatch, "wrapper.decoder_mismatch", "Synchronization pages used different decoders.");
                if (!provenance.Contains(source)) provenance.Add(source);
            }
            foreach (var warning in result.Warnings ?? []) if (!warnings.Contains(warning)) warnings.Add(warning);
            events.AddRange(page.Events.Items);
            if (!page.Events.Truncated) break;
            if (page.Events.NextCursor is not { } next || next <= offset)
                return OperationResult.Failure(ErrorCategory.Internal, "wrapper.sync_paging_invalid", "Synchronization scan did not advance.");
            offset = next;
        }
        try
        {
            var matches = Match(events, cursor, limit);
            return OperationResult.Success(new QueueWaitMatchesValue(first!.Trace, "wholeTrace", first.Clock,
                "sameObjectValueAndDecodedEndAcrossQueues", events.Count, matches), provenance, warnings);
        }
        catch (InvalidOperationException error)
        {
            return OperationResult.Failure(ErrorCategory.Unavailable, "wrapper.sync_match_limit", error.Message);
        }
    }

    internal static Page<QueueWaitMatch> Match(IReadOnlyList<QueueSyncEventFact> events, int cursor, int limit)
    {
        if (events.Count > 100000 || events.Sum(e => (long)e.Objects.Count) > 1000000)
            throw new InvalidOperationException("Synchronization records exceed the bounded join budget.");
        var index = new Dictionary<(string Key, int Type, string Value, string End), List<QueueSyncEventFact>>();
        foreach (var signal in events.Where(e => e.Kind == "signal"))
            foreach (var item in signal.Objects)
            {
                var key = (item.Key, item.TypeCode, item.Value, signal.EndTimestampNs);
                if (!index.TryGetValue(key, out var values)) index[key] = values = [];
                values.Add(signal);
            }
        var waits = events.Where(e => e.Kind == "wait").OrderBy(e => e.SourceOrdinal).ToArray();
        var result = new List<QueueWaitMatch>();
        foreach (var wait in waits.Skip(cursor).Take(limit))
        {
            var objects = new List<QueueObjectMatch>();
            var matchedSignals = new Dictionary<string, QueueSyncEventFact>(StringComparer.Ordinal);
            foreach (var item in wait.Objects)
            {
                index.TryGetValue((item.Key, item.TypeCode, item.Value, wait.EndTimestampNs), out var values);
                var matches = (values ?? []).Where(signal => signal.QueueIndex != wait.QueueIndex)
                    .DistinctBy(signal => signal.Key).OrderBy(signal => signal.SourceOrdinal).ToArray();
                if (matches.Length > 256 || matchedSignals.Count + matches.Length > 1024)
                    throw new InvalidOperationException("One wait has too many matching signals for an exact bounded result.");
                objects.Add(new(item, matches.Length == 0 ? "unresolved" : matches.Length == 1 ? "matched" : "ambiguous",
                    matches.Select(signal => signal.Key).ToArray()));
                foreach (var signal in matches) matchedSignals.TryAdd(signal.Key, signal);
            }
            var state = objects.Count == 0 || objects.All(o => o.State == "unresolved") ? "unresolved" :
                objects.Any(o => o.State == "ambiguous") ? "ambiguous" :
                objects.Any(o => o.State == "unresolved") ? "partiallyMatched" : "matched";
            result.Add(new(wait, state, objects,
                matchedSignals.Values.OrderBy(signal => signal.SourceOrdinal).Select(signal => new QueueSignalMatch(signal,
                    wait.StartNs is { } start && signal.StartNs is { } signalTime ? signalTime - start : null)).ToArray()));
        }
        int? nextCursor = (long)cursor + result.Count < waits.Length ? cursor + result.Count : null;
        return new(result, cursor, limit, waits.Length, result.Count, nextCursor is not null, nextCursor);
    }
}
