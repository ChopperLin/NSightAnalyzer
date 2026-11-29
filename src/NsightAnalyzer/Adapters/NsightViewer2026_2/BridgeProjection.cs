using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal sealed class BridgeSchemaException : Exception
{
    public BridgeSchemaException(string message) : base(message) { }
}

internal sealed class BridgeFactNotFoundException : Exception
{
    public BridgeFactNotFoundException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

internal sealed class BridgeFactUnavailableException : Exception
{
    public BridgeFactUnavailableException(
        string code,
        string message,
        string? detail = null) : base(message)
    {
        Code = code;
        Detail = detail;
    }

    public string Code { get; }

    public string? Detail { get; }
}

/// <summary>
/// The selected event is a single command, not a pass/marker range. Range-grain PC sampling
/// facts have no reliable denominator at that scope (capability matrix SCP-002), so the
/// projection refuses instead of returning a plausible value.
/// </summary>
internal sealed class BridgeScopeUnsupportedException : Exception
{
    public BridgeScopeUnsupportedException(
        string code,
        string message,
        string? detail = null) : base(message)
    {
        Code = code;
        Detail = detail;
    }

    public string Code { get; }

    public string? Detail { get; }
}

internal static partial class BridgeProjection
{
    private static readonly Regex DurationPattern = new(
        @"^\s*(?<bound><)?\s*(?<value>\d+(?:\.\d+)?)\s*(?<unit>ns|us|µs|μs|ms|s)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static JsonElement RequireSingleEventExport(JsonElement root)
    {
        var views = RequiredArray(root, "eventViews");
        if (views.GetArrayLength() != 1)
        {
            throw new BridgeSchemaException(
                $"Expected one Event List view, observed {views.GetArrayLength()}.");
        }
        var export = RequiredObject(views[0], "export");
        if (!RequiredBoolean(export, "totalCountExact"))
        {
            throw new BridgeSchemaException("The Event List total count is not exact.");
        }
        return export;
    }

    private static List<EventFact> ProjectEventNodes(JsonElement nodes)
    {
        var items = new List<EventFact>(nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            items.Add(ProjectEventNode(node));
        }
        return items;
    }

    private static EventFact ProjectEventNode(JsonElement node)
    {
        var key = new EventKey(
            RequiredInt32(node, "ordinal"),
            RequiredInt32Array(node, "path"),
            CellText(node, 1),
            CellText(node, 0) ?? string.Empty);
        return new(
            key,
            RequiredInt32(node, "depth"),
            RequiredInt32(node, "childCount"),
            EmptyToNull(CellText(node, 4)),
            EmptyToNull(CellText(node, 5)),
            EmptyToNull(CellText(node, 6)),
            EmptyToNull(CellText(node, 7)),
            EmptyToNull(CellText(node, 8)),
            EmptyToNull(CellText(node, 9)),
            EmptyToNull(CellText(node, 10)));
    }

    public static TraceEventsValue ProjectEvents(
        JsonElement root,
        int requestedCursor,
        int requestedLimit,
        int? requestedWithinOrdinal = null)
    {
        var export = RequireSingleEventExport(root);
        if (requestedWithinOrdinal is not null)
        {
            if (RequiredInt32(export, "withinOrdinal") != requestedWithinOrdinal.Value)
            {
                throw new BridgeSchemaException(
                    "The bridge applied an unexpected ancestor ordinal filter.");
            }
            if (!RequiredBoolean(export, "withinFound"))
            {
                throw new BridgeFactNotFoundException(
                    "trace.event_not_found",
                    "The exact within-event ordinal was not found in the loaded trace.");
            }
        }
        var offset = RequiredInt32(export, "offset");
        var rawLimit = RequiredInt32(export, "limit");
        if (offset != requestedCursor || rawLimit != requestedLimit)
        {
            throw new BridgeSchemaException(
                $"Event page mismatch: requested {requestedCursor}/{requestedLimit}, " +
                $"observed {offset}/{rawLimit}.");
        }

        var items = ProjectEventNodes(RequiredArray(export, "nodes"));

        var total = RequiredInt32(export, "totalCount");
        var returned = RequiredInt32(export, "returnedCount");
        if (returned != items.Count)
        {
            throw new BridgeSchemaException(
                $"Event returnedCount {returned} does not match {items.Count} projected nodes.");
        }
        var hasMore = RequiredBoolean(export, "hasMore");
        int? next = hasMore ? checked(offset + returned) : null;
        return new(new(
            items,
            offset,
            rawLimit,
            total,
            returned,
            hasMore,
            next));
    }

    public static EventNameMatchesValue ProjectEventNameMatches(
        JsonElement root,
        int requestedCursor,
        int requestedLimit,
        string requestedName,
        bool contains)
    {
        var export = RequireSingleEventExport(root);
        var offset = RequiredInt32(export, "offset");
        var rawLimit = RequiredInt32(export, "limit");
        if (offset != requestedCursor || rawLimit != requestedLimit)
        {
            throw new BridgeSchemaException(
                $"Event name page mismatch: requested {requestedCursor}/{requestedLimit}, " +
                $"observed {offset}/{rawLimit}.");
        }
        if (RequiredInt32(export, "nameColumn") != 0 ||
            RequiredString(export, "nameMode") != "include" ||
            !RequiredBoolean(export, "includeAncestors"))
        {
            throw new BridgeSchemaException(
                "The event name projection requires the bridge name filter with ancestors.");
        }
        var appliedName = contains
            ? OptionalString(export, "nameContains")
            : OptionalString(export, "nameExact");
        if (appliedName != requestedName)
        {
            throw new BridgeSchemaException(
                "The bridge applied a different event name than requested.");
        }

        var matches = ProjectEventNodes(RequiredArray(export, "nodes"));
        var ancestors = ProjectEventNodes(RequiredArray(export, "ancestorNodes"));
        if (ancestors.Count != RequiredInt32(export, "ancestorCount"))
        {
            throw new BridgeSchemaException(
                "Event ancestorCount does not match the projected ancestor nodes.");
        }
        var seen = new HashSet<int>();
        var previous = -1;
        foreach (var ancestor in ancestors)
        {
            var ordinal = ancestor.Key.PreorderOrdinal!.Value;
            if (!seen.Add(ordinal) || ordinal <= previous)
            {
                throw new BridgeSchemaException(
                    "Event ancestors are not a strictly increasing distinct set.");
            }
            previous = ordinal;
        }

        var total = RequiredInt32(export, "totalCount");
        var returned = RequiredInt32(export, "returnedCount");
        if (returned != matches.Count)
        {
            throw new BridgeSchemaException(
                $"Event returnedCount {returned} does not match {matches.Count} projected nodes.");
        }
        var hasMore = RequiredBoolean(export, "hasMore");
        int? next = hasMore ? checked(offset + returned) : null;
        return new(
            RequiredInt32(export, "visitedCount"),
            ancestors,
            new(matches, offset, rawLimit, total, returned, hasMore, next));
    }

    public static EventCandidatesValue ProjectEventCandidates(
        JsonElement root,
        int requestedCursor,
        int requestedLimit,
        string requestedNameContains,
        int? requestedWithinOrdinal)
    {
        var matches = ProjectEventNameMatches(
            root,
            requestedCursor,
            requestedLimit,
            requestedNameContains,
            contains: true);
        var export = RequireSingleEventExport(root);
        var rawWithin = RequiredInt32(export, "withinOrdinal");
        EventFact? withinScope = null;
        if (requestedWithinOrdinal is null)
        {
            if (rawWithin != -1)
            {
                throw new BridgeSchemaException(
                    "The bridge applied an unexpected event ancestor scope.");
            }
        }
        else
        {
            if (rawWithin != requestedWithinOrdinal.Value ||
                !RequiredBoolean(export, "withinFound"))
            {
                throw new BridgeFactNotFoundException(
                    "wrapper.within_event_not_found",
                    "The exact ancestor preorder ordinal was not found.");
            }
            withinScope = ProjectEventNode(RequiredObject(export, "withinNode"));
            if (withinScope.Key.PreorderOrdinal != requestedWithinOrdinal.Value)
            {
                throw new BridgeSchemaException(
                    "The returned event ancestor scope differs from the request.");
            }
        }

        foreach (var match in matches.Matches.Items)
        {
            if (!match.Key.Description.Contains(
                    requestedNameContains,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new BridgeSchemaException(
                    "The event finder returned a name outside the requested substring.");
            }
            if (withinScope is not null &&
                (match.Key.TreePath.Count <= withinScope.Key.TreePath.Count ||
                    !match.Key.TreePath.Take(withinScope.Key.TreePath.Count)
                        .SequenceEqual(withinScope.Key.TreePath)))
            {
                throw new BridgeSchemaException(
                    "The event finder returned a row outside the requested ancestor.");
            }
        }

        for (var index = 1; index < matches.Matches.Items.Count; index++)
        {
            if (matches.Matches.Items[index - 1].Key.PreorderOrdinal >=
                matches.Matches.Items[index].Key.PreorderOrdinal)
            {
                throw new BridgeSchemaException(
                    "Event candidates are not in strict preorder ordinal order.");
            }
        }

        var ancestors = withinScope is null
            ? matches.Ancestors
            : matches.Ancestors.Where(item =>
                item.Key.TreePath.Count > withinScope.Key.TreePath.Count &&
                item.Key.TreePath.Take(withinScope.Key.TreePath.Count)
                    .SequenceEqual(withinScope.Key.TreePath)).ToArray();
        return new(
            matches.TotalEventCount,
            withinScope,
            ancestors,
            matches.Matches);
    }

    /// <summary>
    /// Projects the range-grain skeleton. The bridge filters rows; this keeps
    /// each row's true preorder ordinal, so an outline ordinal addresses the
    /// same event as trace.events without a second lookup.
    /// </summary>
    public static TraceOutlineValue ProjectOutline(
        JsonElement root,
        int requestedCursor,
        int requestedLimit,
        string requestedGrain)
    {
        var export = RequireSingleEventExport(root);
        var offset = RequiredInt32(export, "offset");
        var rawLimit = RequiredInt32(export, "limit");
        if (offset != requestedCursor || rawLimit != requestedLimit)
        {
            throw new BridgeSchemaException(
                $"Outline page mismatch: requested {requestedCursor}/{requestedLimit}, " +
                $"observed {offset}/{rawLimit}.");
        }
        if (RequiredInt32(export, "filterColumn") != 1)
        {
            throw new BridgeSchemaException(
                "The outline projection requires the bridge event-range filter.");
        }
        var expectedNameMode = requestedGrain switch
        {
            EventGrain.Container => "include",
            EventGrain.Marker => "exclude",
            _ => null,
        };
        if (expectedNameMode is not null &&
            (RequiredInt32(export, "nameColumn") != 0 ||
                RequiredString(export, "nameMode") != expectedNameMode))
        {
            throw new BridgeSchemaException(
                $"The outline projection requested grain '{requestedGrain}' but " +
                "the bridge did not apply the matching name filter.");
        }

        var nodes = RequiredArray(export, "nodes");
        var items = new List<OutlineFact>(nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            var description = CellText(node, 0) ?? string.Empty;
            var eventRange = CellText(node, 1);
            if (eventRange is null || !eventRange.Contains('-', StringComparison.Ordinal))
            {
                throw new BridgeSchemaException(
                    "The outline filter returned a row that is not a range.");
            }
            var key = new EventKey(
                RequiredInt32(node, "ordinal"),
                RequiredInt32Array(node, "path"),
                eventRange,
                description);
            var grain = EventGrain.Classify(description);
            if (!EventGrain.IsSelected(requestedGrain, description))
            {
                throw new BridgeSchemaException(
                    $"The bridge returned a '{grain}' row under grain " +
                    $"'{requestedGrain}'.");
            }
            items.Add(new(
                key,
                RequiredInt32(node, "depth"),
                RequiredInt32(node, "childCount"),
                grain,
                EmptyToNull(CellText(node, 8)),
                EmptyToNull(CellText(node, 9)),
                EmptyToNull(CellText(node, 10))));
        }

        var total = RequiredInt32(export, "totalCount");
        var returned = RequiredInt32(export, "returnedCount");
        if (returned != items.Count)
        {
            throw new BridgeSchemaException(
                $"Outline returnedCount {returned} does not match {items.Count} projected nodes.");
        }
        var hasMore = RequiredBoolean(export, "hasMore");
        int? next = hasMore ? checked(offset + returned) : null;
        return new(
            RequiredInt32(export, "visitedCount"),
            new(items, offset, rawLimit, total, returned, hasMore, next));
    }

    public static RangeCandidatesValue ProjectRangeCandidates(
        JsonElement root,
        int requestedCursor,
        int requestedLimit,
        string? requestedNameContains,
        string requestedGrain,
        int? requestedWithinOrdinal)
    {
        var export = RequireSingleEventExport(root);
        var offset = RequiredInt32(export, "offset");
        var rawLimit = RequiredInt32(export, "limit");
        if (offset != requestedCursor || rawLimit != requestedLimit)
        {
            throw new BridgeSchemaException(
                $"Range candidate page mismatch: requested {requestedCursor}/{requestedLimit}, " +
                $"observed {offset}/{rawLimit}.");
        }
        if (RequiredInt32(export, "filterColumn") != 1 ||
            RequiredInt32(export, "sortDurationColumn") != 10 ||
            !RequiredBoolean(export, "includeAncestors"))
        {
            throw new BridgeSchemaException(
                "Range candidates require the event-range filter, duration ordering and ancestors.");
        }

        if (requestedNameContains is null)
        {
            if (RequiredInt32(export, "nameColumn") != -1)
            {
                throw new BridgeSchemaException(
                    "The bridge applied an unexpected range-name filter.");
            }
        }
        else if (RequiredInt32(export, "nameColumn") != 0 ||
            OptionalString(export, "nameContains") != requestedNameContains)
        {
            throw new BridgeSchemaException(
                "The bridge applied a different range-name substring than requested.");
        }

        var expectedGrainMode = requestedGrain switch
        {
            EventGrain.Container => "include",
            EventGrain.Marker => "exclude",
            _ => null,
        };
        if (expectedGrainMode is null)
        {
            if (RequiredInt32(export, "grainColumn") != -1)
            {
                throw new BridgeSchemaException(
                    "The bridge applied an unexpected range-grain filter.");
            }
        }
        else if (RequiredInt32(export, "grainColumn") != 0 ||
            RequiredString(export, "grainMode") != expectedGrainMode ||
            !RequiredStringArray(export, "grainPrefixes")
                .SequenceEqual(EventGrain.ContainerPrefixes) ||
            !RequiredStringArray(export, "grainSubstrings")
                .SequenceEqual(EventGrain.ContainerSubstrings))
        {
            throw new BridgeSchemaException(
                $"The bridge applied a different '{requestedGrain}' grain filter.");
        }

        var rawWithin = RequiredInt32(export, "withinOrdinal");
        EventFact? withinScope = null;
        if (requestedWithinOrdinal is null)
        {
            if (rawWithin != -1)
            {
                throw new BridgeSchemaException(
                    "The bridge applied an unexpected ancestor scope.");
            }
        }
        else
        {
            if (rawWithin != requestedWithinOrdinal.Value ||
                !RequiredBoolean(export, "withinFound"))
            {
                throw new BridgeFactNotFoundException(
                    "wrapper.within_event_not_found",
                    "The exact ancestor preorder ordinal was not found.");
            }
            withinScope = ProjectEventNode(RequiredObject(export, "withinNode"));
            if (withinScope.Key.PreorderOrdinal != requestedWithinOrdinal.Value)
            {
                throw new BridgeSchemaException(
                    "The returned ancestor scope differs from the request.");
            }
        }

        var nodes = RequiredArray(export, "nodes");
        var candidates = new List<FindRangeCandidate>(nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            var eventFact = ProjectEventNode(node);
            var eventRange = eventFact.Key.EventRange;
            if (eventRange is null || !eventRange.Contains('-', StringComparison.Ordinal))
            {
                throw new BridgeSchemaException(
                    "The range finder returned a single-command event.");
            }
            if (requestedNameContains is not null &&
                !eventFact.Key.Description.Contains(
                    requestedNameContains, StringComparison.OrdinalIgnoreCase))
            {
                throw new BridgeSchemaException(
                    "The range finder returned a name outside the requested substring.");
            }
            if (!EventGrain.IsSelected(requestedGrain, eventFact.Key.Description))
            {
                throw new BridgeSchemaException(
                    "The range finder returned a row outside the requested grain.");
            }
            if (withinScope is not null &&
                (eventFact.Key.TreePath.Count <= withinScope.Key.TreePath.Count ||
                    !eventFact.Key.TreePath.Take(withinScope.Key.TreePath.Count)
                        .SequenceEqual(withinScope.Key.TreePath)))
            {
                throw new BridgeSchemaException(
                    "The range finder returned a row outside the requested ancestor.");
            }

            candidates.Add(new(
                new(
                    eventFact.Key,
                    eventFact.Depth,
                    eventFact.ChildCount,
                    EventGrain.Classify(eventFact.Key.Description),
                    eventFact.Start,
                    eventFact.End,
                    eventFact.Duration),
                ParseDuration(eventFact.Duration)));
        }

        for (var index = 1; index < candidates.Count; index++)
        {
            var previous = candidates[index - 1];
            var current = candidates[index];
            if (CompareDurationOrder(previous, current) > 0)
            {
                throw new BridgeSchemaException(
                    "Range candidates are not ordered by duration descending then preorder ordinal.");
            }
        }

        var rawAncestors = ProjectEventNodes(RequiredArray(export, "ancestorNodes"));
        if (rawAncestors.Count != RequiredInt32(export, "ancestorCount") ||
            rawAncestors.Select(item => item.Key.PreorderOrdinal).Distinct().Count() != rawAncestors.Count ||
            !rawAncestors.Select(item => item.Key.PreorderOrdinal!.Value)
                .SequenceEqual(rawAncestors.Select(item => item.Key.PreorderOrdinal!.Value).Order()))
        {
            throw new BridgeSchemaException(
                "Range candidate ancestors are not a strictly increasing distinct set.");
        }
        var ancestors = withinScope is null
            ? rawAncestors
            : rawAncestors.Where(item =>
                item.Key.TreePath.Count > withinScope.Key.TreePath.Count &&
                item.Key.TreePath.Take(withinScope.Key.TreePath.Count)
                    .SequenceEqual(withinScope.Key.TreePath)).ToList();

        var total = RequiredInt32(export, "totalCount");
        var returned = RequiredInt32(export, "returnedCount");
        if (returned != candidates.Count)
        {
            throw new BridgeSchemaException(
                "Range candidate returnedCount does not match the projected rows.");
        }
        var hasMore = RequiredBoolean(export, "hasMore");
        int? next = hasMore ? checked(offset + returned) : null;
        return new(
            RequiredInt32(export, "visitedCount"),
            withinScope,
            ancestors,
            new(candidates, offset, rawLimit, total, returned, hasMore, next));
    }

    public static EventParametersValue ProjectEventParameters(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        var models = RequiredArray(root, "models");
        if (models.GetArrayLength() != 1)
        {
            throw new BridgeSchemaException(
                $"Expected one Event Parameters model, observed {models.GetArrayLength()}.");
        }

        var export = RequiredObject(models[0], "export");
        ValidateCompleteModel(export, "Event Parameters");
        var nodes = RequiredArray(export, "nodes");
        if (nodes.GetArrayLength() == 0)
        {
            throw new BridgeSchemaException("The Event Parameters model is unexpectedly empty.");
        }

        var namesByPath = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in nodes.EnumerateArray())
        {
            namesByPath[PathKey(RequiredInt32Array(node, "path"))] =
                CellText(node, 0) ?? string.Empty;
        }

        var command = string.Empty;
        var parameters = new List<EventParameterFact>();
        foreach (var node in nodes.EnumerateArray())
        {
            var depth = RequiredInt32(node, "depth");
            var name = CellText(node, 0) ?? string.Empty;
            if (depth == 0 && command.Length == 0)
            {
                command = name;
                continue;
            }
            if (depth == 0)
            {
                throw new BridgeSchemaException(
                    "The Event Parameters model contains multiple root commands.");
            }

            var numericPath = RequiredInt32Array(node, "path");
            var semanticPath = new List<string>();
            for (var length = 2; length <= numericPath.Count; length++)
            {
                var prefix = PathKey(numericPath.Take(length));
                if (namesByPath.TryGetValue(prefix, out var segment))
                {
                    semanticPath.Add(segment);
                }
            }
            var valueElement = CellValue(node, 1, "display");
            parameters.Add(new(
                semanticPath,
                name,
                ToSafeValue(valueElement),
                SafeValueKind(valueElement),
                EmptyToNull(CellText(node, 2)),
                depth));
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            throw new BridgeSchemaException("The Event Parameters command name is missing.");
        }
        ValidateEventParameterDomains(command, parameters);
        return new(scope, command, parameters);
    }

    private static void ValidateEventParameterDomains(
        string command,
        IReadOnlyList<EventParameterFact> parameters)
    {
        const long d3d12DispatchMaximumThreadGroupsPerDimension = 65_535;
        if (!command.Equals("Dispatch", StringComparison.Ordinal))
        {
            return;
        }

        foreach (var parameter in parameters)
        {
            if (parameter.Name is not (
                    "ThreadGroupCountX" or
                    "ThreadGroupCountY" or
                    "ThreadGroupCountZ") ||
                parameter.Value is not long observed ||
                observed <= d3d12DispatchMaximumThreadGroupsPerDimension)
            {
                continue;
            }

            throw new BridgeFactUnavailableException(
                "trace.event_parameter_out_of_domain",
                "The Viewer-decoded Dispatch parameter is outside the D3D12 semantic domain.",
                $"parameter={parameter.Name}; observed={observed}; " +
                $"maximum={d3d12DispatchMaximumThreadGroupsPerDimension}");
        }
    }

    public static RangeMetricsValue ProjectRangeMetrics(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        IReadOnlyList<string> requestedTables,
        int cursor,
        int limit)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "Range metrics");
        var views = RequiredArray(root, "metricViews");
        var rawTables = new List<RawMetricTable>(views.GetArrayLength());
        var tableOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var rawIndex = 0;
        foreach (var view in views.EnumerateArray())
        {
            var export = RequiredObject(view, "export");
            ValidateCompleteModel(export, "Warp Metrics");
            var headers = HeadersByColumn(export);
            if (IsEmptyUnnamedMetricView(export, headers, catalogOnly: false))
            {
                continue;
            }
            if (!headers.TryGetValue(0, out var tableName) ||
                string.IsNullOrWhiteSpace(tableName))
            {
                throw new BridgeSchemaException("A Warp Metrics table has no semantic name.");
            }
            var occurrence = tableOccurrences.GetValueOrDefault(tableName);
            tableOccurrences[tableName] = occurrence + 1;
            rawTables.Add(new(tableName, occurrence, rawIndex++, export, headers));
        }

        rawTables.Sort((left, right) =>
        {
            var name = string.CompareOrdinal(left.Name, right.Name);
            return name != 0 ? name : left.Occurrence.CompareTo(right.Occurrence);
        });

        var selectedTables = requestedTables.Count == 0
            ? rawTables
            : rawTables.Where(table => requestedTables.Any(requested =>
                    requested.Equals(table.Name, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        var missingTables = requestedTables
            .Where(requested => !rawTables.Any(table =>
                requested.Equals(table.Name, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (missingTables.Length > 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.metric_table_not_found",
                $"Requested metric tables are absent in the selected range: {string.Join(", ", missingTables)}.");
        }

        var metrics = new List<RangeMetricFact>();
        var selectedRowCount = 0;
        var sourceOrdinal = 0;
        foreach (var table in rawTables)
        {
            var includeTable = selectedTables.Contains(table);
            var headerOccurrences = OccurrencesByColumn(table.Headers);
            var rowOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            var nodes = RequiredArray(table.Export, "nodes");
            if (includeTable)
            {
                selectedRowCount += RequiredInt32(table.Export, "totalCount");
            }

            foreach (var node in nodes.EnumerateArray())
            {
                var rowName = CellText(node, 0) ?? string.Empty;
                var rowOccurrence = rowOccurrences.GetValueOrDefault(rowName);
                rowOccurrences[rowName] = rowOccurrence + 1;
                var description = EmptyToNull(CellTooltipText(node, 0));
                var cells = RequiredArray(node, "cells");
                foreach (var cell in cells.EnumerateArray())
                {
                    var column = RequiredInt32(cell, "column");
                    if (column == 0)
                    {
                        continue;
                    }
                    var currentSourceOrdinal = sourceOrdinal++;
                    if (!includeTable || !table.Headers.TryGetValue(column, out var columnName))
                    {
                        continue;
                    }

                    var display = OptionalProperty(cell, "display");
                    var precise = OptionalProperty(cell, "tooltip");
                    var displayValue = ToSafeValue(display);
                    metrics.Add(new(
                        table.Name,
                        table.Occurrence,
                        rowName,
                        rowOccurrence,
                        columnName,
                        headerOccurrences[column],
                        currentSourceOrdinal,
                        displayValue,
                        ToSafeValue(precise),
                        SafeValueKind(display),
                        UnitFromHeader(columnName),
                        description,
                        Availability(displayValue)));
                }
            }
        }

        var total = metrics.Count;
        RangeMetricFact[] pageItems = cursor >= total
            ? []
            : metrics.Skip(cursor).Take(limit).ToArray();
        int? nextCursor = cursor + pageItems.Length < total
            ? cursor + pageItems.Length
            : null;
        return new(
            scope,
            selectedTables.Count,
            selectedRowCount,
            new(
                pageItems,
                cursor,
                limit,
                total,
                pageItems.Length,
                nextCursor is not null,
                nextCursor));
    }

    public static RangeMetricCatalogValue ProjectRangeMetricCatalog(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        int cursor,
        int limit)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "Range metric catalog");
        var views = RequiredArray(root, "metricViews");
        var tableOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var tables = new List<RangeMetricTableFact>(views.GetArrayLength());
        var sourceOrdinal = 0;
        foreach (var view in views.EnumerateArray())
        {
            var export = RequiredObject(view, "export");
            if (!RequiredBoolean(export, "catalogOnly") ||
                !RequiredBoolean(export, "totalCountExact") ||
                RequiredBoolean(export, "truncated"))
            {
                throw new BridgeSchemaException(
                    "The Warp Metrics catalog projection was not header-only and complete.");
            }
            var headers = HeadersByColumn(export);
            if (IsEmptyUnnamedMetricView(export, headers, catalogOnly: true))
            {
                continue;
            }
            if (!headers.TryGetValue(0, out var tableName) ||
                string.IsNullOrWhiteSpace(tableName))
            {
                throw new BridgeSchemaException(
                    "A Warp Metrics catalog table has no semantic name.");
            }
            var tableOccurrence = tableOccurrences.GetValueOrDefault(tableName);
            tableOccurrences[tableName] = tableOccurrence + 1;
            var headerOccurrences = OccurrencesByColumn(headers);
            var columns = headers
                .Where(pair => pair.Key > 0)
                .OrderBy(pair => pair.Key)
                .Select(pair => new RangeMetricColumnFact(
                    pair.Key,
                    pair.Value,
                    headerOccurrences[pair.Key],
                    UnitFromHeader(pair.Value)))
                .ToArray();
            var rowCount = RequiredInt32(export, "rowCount");
            if (RequiredInt32(export, "columnCount") != headers.Count)
            {
                throw new BridgeSchemaException(
                    "A Warp Metrics catalog header count does not match columnCount.");
            }
            tables.Add(new(
                tableName,
                tableOccurrence,
                sourceOrdinal++,
                rowCount,
                rowCount == 0 ? "empty" : "available",
                columns));
        }

        tables.Sort((left, right) =>
        {
            var name = string.CompareOrdinal(left.Name, right.Name);
            return name != 0
                ? name
                : left.NameOccurrence.CompareTo(right.NameOccurrence);
        });
        var total = tables.Count;
        RangeMetricTableFact[] pageItems = cursor >= total
            ? []
            : tables.Skip(cursor).Take(limit).ToArray();
        int? next = cursor + pageItems.Length < total
            ? cursor + pageItems.Length
            : null;
        return new(
            scope,
            new(
                pageItems,
                cursor,
                limit,
                total,
                pageItems.Length,
                next is not null,
                next));
    }

    public static RangeShadersValue ProjectRangeShaders(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        string? requestedHash,
        int? requestedHashOccurrence,
        int cursor,
        int limit,
        bool sampledOnly = false,
        string sort = "preorder",
        string? stageContains = null)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "Range shader inventory");
        var shaderModel = RequireModelOfClass(
            root,
            "NV::ShaderProfiler::UI::SampleItemTreeModel",
            "shader inventory");

        var export = RequiredObject(shaderModel, "export");
        ValidateCompleteModel(export, "Shader inventory");
        var nodes = RequiredArray(export, "nodes");
        var nodesByPath = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var node in nodes.EnumerateArray())
        {
            nodesByPath[PathKey(RequiredInt32Array(node, "path"))] = node;
        }

        var hashOccurrences = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var shaders = new List<RangeShaderFact>();
        foreach (var node in nodes.EnumerateArray())
        {
            var childCount = RequiredInt32(node, "childCount");
            var stage = CellText(node, 0) ?? string.Empty;
            var name = CellText(node, 2) ?? string.Empty;
            var hash = NormalizeShaderHash(CellText(node, 3));
            if (IsUnattributedSampleSummary(node, stage, name, hash))
            {
                continue;
            }
            if (childCount > 0 && hash is null)
            {
                continue;
            }

            var path = RequiredInt32Array(node, "path");
            string? pipeline = null;
            if (path.Count > 1)
            {
                var parentKey = PathKey(path.Take(path.Count - 1));
                if (nodesByPath.TryGetValue(parentKey, out var parent))
                {
                    pipeline = EmptyToNull(CellText(parent, 2));
                }
            }

            var occurrenceKey = hash is null ? string.Empty : $"{stage}|{hash}";
            var hashOccurrence = hash is null
                ? 0
                : hashOccurrences.GetValueOrDefault(occurrenceKey);
            if (hash is not null)
            {
                hashOccurrences[occurrenceKey] = hashOccurrence + 1;
            }
            if (requestedHash is not null &&
                (!requestedHash.Equals(hash, StringComparison.OrdinalIgnoreCase) ||
                 requestedHashOccurrence is not null &&
                 requestedHashOccurrence.Value != hashOccurrence))
            {
                continue;
            }

            var correlationTooltip = CellTooltipText(node, 4) ?? string.Empty;
            var correlationName = EmptyToNull(CellText(node, 4));
            var correlation = new ShaderCorrelationInfo(
                correlationName is null or "--" or "None" or "N/A"
                    ? "unavailable"
                    : "available",
                correlationName,
                EmptyToNull(CellText(node, 5)),
                MissingPdb(correlationTooltip),
                correlationTooltip.Contains(
                    "Successfully got SASS debug info", StringComparison.Ordinal),
                correlationTooltip.Contains(
                    "Successfully got SASS to IL line table", StringComparison.Ordinal));

            var instructionTooltip = CellTooltipText(node, 12) ?? string.Empty;
            var stalls = new List<ShaderStallFact>();
            for (var rank = 1; rank <= 3; rank++)
            {
                var column = 13 + rank;
                var count = ToInt64(CellValue(node, column, "display"));
                if (count is null)
                {
                    continue;
                }
                var reason = FirstStallReason(CellTooltipText(node, column));
                stalls.Add(new(rank, reason ?? $"rank-{rank}", count.Value));
            }

            var dependencyCell = CellValue(node, 13, "display");
            var (dependencySamples, dependencyAvailability) =
                ProjectDependencySamples(dependencyCell);
            shaders.Add(new(
                new(
                    RequiredInt32(node, "ordinal"),
                    path,
                    stage,
                    name,
                    hash,
                    hashOccurrence,
                    pipeline),
                RequiredSampleCount(CellValue(node, 6, "display"), "shader samples"),
                ToInt32(CellValue(node, 7, "display")),
                ToInt32(CellValue(node, 8, "display")),
                EmptyToNull(CellText(node, 9)),
                EmptyToNull(CellText(node, 10)),
                ToInt32(CellValue(node, 11, "display")),
                StaticInstructionCount(instructionTooltip),
                dependencySamples,
                AverageWarpLatency(CellTooltipText(node, 38)),
                correlation,
                ParseInstructionMix(instructionTooltip),
                stalls,
                SampleCountAvailability(CellValue(node, 6, "display")),
                dependencyAvailability,
                ProjectShaderStallBreakdown(CellValue(node, 6, "display"))));
        }

        if (requestedHash is not null && shaders.Count == 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.shader_not_found",
                "The exact shader hash/occurrence was not found in the selected range.");
        }

        IEnumerable<RangeShaderFact> filtered = shaders;
        if (sampledOnly)
        {
            filtered = filtered.Where(shader => shader.SampleCount > 0);
        }
        if (!string.IsNullOrWhiteSpace(stageContains))
        {
            filtered = filtered.Where(shader =>
                shader.Key.Stage.Contains(stageContains, StringComparison.OrdinalIgnoreCase));
        }
        if (sort.Equals("samples-desc", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered
                .OrderByDescending(shader => shader.SampleCount)
                .ThenBy(shader => shader.Key.Stage, StringComparer.Ordinal)
                .ThenBy(shader => shader.Key.Hash, StringComparer.Ordinal)
                .ThenBy(shader => shader.Key.HashOccurrence)
                .ThenBy(shader => shader.Key.Name, StringComparer.Ordinal)
                .ThenBy(shader => shader.Key.Pipeline, StringComparer.Ordinal);
        }
        var projectedShaders = filtered as IReadOnlyList<RangeShaderFact> ?? filtered.ToArray();

        var total = projectedShaders.Count;
        RangeShaderFact[] pageItems = cursor >= total
            ? []
            : projectedShaders.Skip(cursor).Take(limit).ToArray();
        int? next = cursor + pageItems.Length < total
            ? cursor + pageItems.Length
            : null;
        return new(
            scope,
            new(
                pageItems,
                cursor,
                limit,
                total,
                pageItems.Length,
                next is not null,
                next));
    }

    public static ShaderProfileValue ProjectShaderProfile(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        string requestedStage,
        string requestedHash,
        int requestedHashOccurrence)
    {
        var inventory = ProjectRangeShaders(
            root,
            requestedOrdinal,
            requestedPath,
            requestedHash,
            requestedHashOccurrence,
            0,
            int.MaxValue);
        var matches = inventory.Shaders.Items
            .Where(item =>
                item.Key.Stage.Equals(
                    requestedStage, StringComparison.OrdinalIgnoreCase) &&
                item.Key.Hash?.Equals(
                    requestedHash, StringComparison.OrdinalIgnoreCase) == true &&
                item.Key.HashOccurrence == requestedHashOccurrence)
            .ToArray();
        if (matches.Length == 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.shader_not_found",
                "The exact shader stage/hash/occurrence was not found in the selected range.");
        }
        if (matches.Length != 1)
        {
            throw new BridgeSchemaException(
                "The exact ShaderKey matched more than one shader row.");
        }
        return new(inventory.Scope, matches[0]);
    }

    public static RangeInstructionMixValue ProjectRangeInstructionMix(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        int cursor,
        int limit)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "Range instruction mix");
        var mixModel = RequireModelOfClass(
            root,
            "NV::ShaderProfiler::UI::InstructionMixModel",
            "range instruction mix");
        var export = RequiredObject(mixModel, "export");
        if (export.TryGetProperty("emptyModel", out _) &&
            RequiredBoolean(export, "emptyModel"))
        {
            throw new BridgeFactUnavailableException(
                "trace.range_instruction_mix_not_loaded",
                "The Viewer did not load range Instruction Mix rows for the exact selected scope.",
                "The model was present but empty; this state is not accepted as a successful empty fact set.");
        }
        ValidateCompleteModel(export, "Range instruction mix");
        var headers = HeadersByColumn(export);
        var expectedHeaders = new[]
        {
            "Pipe", "Family", "Operation", "Samples", "Instructions",
        };
        for (var column = 0; column < expectedHeaders.Length; column++)
        {
            if (!headers.TryGetValue(column, out var observed) ||
                observed != expectedHeaders[column])
            {
                throw new BridgeSchemaException(
                    "The range Instruction Mix columns changed.");
            }
        }

        var facts = new List<RangeInstructionMixFact>();
        foreach (var node in RequiredArray(export, "nodes").EnumerateArray())
        {
            var pipe = CellText(node, 0) ?? string.Empty;
            var family = CellText(node, 1) ?? string.Empty;
            var instructionCount = ToInt64(CellValue(node, 4, "display"));
            if (string.IsNullOrWhiteSpace(pipe) ||
                string.IsNullOrWhiteSpace(family) ||
                instructionCount is null)
            {
                throw new BridgeSchemaException(
                    "A range Instruction Mix row has an incomplete identity/value.");
            }
            var stalls = ProjectStalls(CellValue(node, 3, "display"));
            facts.Add(new(
                RequiredInt32(node, "ordinal"),
                pipe,
                family,
                EmptyToNull(CellText(node, 2)),
                stalls.Sum(stall => stall.SampleCount),
                instructionCount.Value,
                stalls));
        }

        // The Viewer's own row order is not stable for rows tied on sample
        // count: the same range has been observed emitting equal-sample
        // categories in either order across runs. Ordering by the row's own
        // identity makes the projection reproducible, and sourceOrdinal is
        // renumbered to that order so it stays a stable cursor rather than a
        // record of an arbitrary model position.
        var ordered = facts
            .OrderBy(fact => fact.Pipe, StringComparer.Ordinal)
            .ThenBy(fact => fact.Family, StringComparer.Ordinal)
            .ThenBy(fact => fact.Operation, StringComparer.Ordinal)
            .Select((fact, index) => fact with { SourceOrdinal = index })
            .ToArray();

        var total = ordered.Length;
        RangeInstructionMixFact[] page = cursor >= total
            ? []
            : ordered.Skip(cursor).Take(limit).ToArray();
        int? nextCursor = cursor + page.Length < total
            ? cursor + page.Length
            : null;
        return new(
            scope,
            new(
                page,
                cursor,
                limit,
                total,
                page.Length,
                nextCursor is not null,
                nextCursor));
    }

    internal static ShaderSourceSelection ResolveShaderSourceSelection(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        string stage,
        string hash,
        int occurrence)
    {
        var inventory = ProjectRangeShaders(root, requestedOrdinal, requestedPath,
            null, null, 0, int.MaxValue);
        var sameHash = inventory.Shaders.Items
            .Where(item => hash.Equals(item.Key.Hash, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (sameHash.Length == 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.shader_not_found",
                "The exact shader hash/occurrence was not found in the selected range.");
        }
        var matches = sameHash
            .Where(item => item.Key.Stage.Equals(stage, StringComparison.OrdinalIgnoreCase) &&
                item.Key.HashOccurrence == occurrence).ToArray();
        if (matches.Length == 0)
        {
            throw new BridgeFactNotFoundException("trace.shader_not_found",
                "The exact shader stage/hash/occurrence was not found in the selected range.");
        }
        if (matches.Length != 1)
        {
            throw new BridgeSchemaException("The requested ShaderKey is not unique.");
        }
        var target = matches[0];
        var selected = target.Key;
        if (sameHash.Count(item =>
                item.Key.Stage == selected.Stage && item.Key.Name == selected.Name &&
                item.Key.Pipeline == selected.Pipeline) != 1)
        {
            throw new BridgeFactUnavailableException(
                "trace.shader_source_identity_ambiguous",
                "The pinned source selector cannot distinguish repeated shaders with the same stage, hash, name and pipeline.",
                "The inventory occurrence remains valid; source attribution for this duplicate is unavailable.");
        }

        // Ray-tracing state objects reuse export names with an empty pipeline
        // label, so a Source-panel label can repeat across state objects. On the
        // real DXR traces the panel lists one label per correlated shader, in
        // inventory order. A shader outside that list keeps the first label
        // occurrence; either way the on-screen provider must carry the hash.
        var label = SourceComboLabel(selected);
        var correlated = inventory.Shaders.Items
            .Where(item => item.Correlation.Availability == "available")
            .ToArray();
        var labels = correlated.Select(item => SourceComboLabel(item.Key)).ToArray();
        var comboIndex = Array.FindIndex(correlated, item => ReferenceEquals(item, target));
        var comboOccurrence = comboIndex < 0
            ? 0
            : labels.Take(comboIndex).Count(candidate => candidate == label);
        return new ShaderSourceSelection(
            inventory.Scope, selected, 0, label, comboOccurrence, labels, comboIndex);
    }

    private static string SourceComboLabel(ShaderKey key) =>
        string.IsNullOrEmpty(key.Pipeline) ? key.Name : $"{key.Pipeline} - {key.Name}";

    /// <summary>
    /// The shader entries lead the list in inventory order. With a PDB loaded the
    /// Viewer appends the PDB's source files after them; those never repeat the
    /// shader label, so they cannot shift the label occurrence.
    /// </summary>
    private static bool ComboListCloses(string[] items, ShaderSourceSelection selection) =>
        items.Length >= selection.ComboLabels.Count &&
        items.Take(selection.ComboLabels.Count).SequenceEqual(selection.ComboLabels, StringComparer.Ordinal) &&
        !items.Skip(selection.ComboLabels.Count).Contains(selection.ComboLabel, StringComparer.Ordinal);

    private static bool SameRequiredCells(JsonElement echoed, string expectedJson)
    {
        using var expected = JsonDocument.Parse(expectedJson);
        static string Key(JsonElement cell) =>
            cell.TryGetProperty("parentColumn", out var parent)
                ? $"p{parent.GetInt32()}={RequiredString(cell, "value")}"
                : $"c{RequiredInt32(cell, "column")}={RequiredString(cell, "value")}";
        return echoed.ValueKind == JsonValueKind.Array &&
            echoed.EnumerateArray().Select(Key)
                .SequenceEqual(expected.RootElement.EnumerateArray().Select(Key), StringComparer.Ordinal);
    }

    /// <summary>
    /// A repeated Source-panel label is selected by its occurrence. That is only
    /// sound when the Viewer's complete list closes against the inventory's
    /// correlated shaders in order and the final selection is the target index.
    /// </summary>
    private static void VerifyRepeatedComboSelection(
        JsonElement root,
        JsonElement currentCombo,
        ShaderSourceSelection selection)
    {
        const string code = "trace.shader_source_identity_ambiguous";
        var currentIndex = RequiredInt32(currentCombo, "index");
        if (!root.TryGetProperty("combos", out var combos) || combos.ValueKind != JsonValueKind.Array)
        {
            throw new BridgeFactUnavailableException(code,
                "The repeated Source-panel shader label cannot be verified without the Viewer's shader list.",
                $"label={selection.ComboLabel}");
        }
        var closing = combos.EnumerateArray().Where(combo =>
            OptionalProperty(combo, "currentIndex").ValueKind == JsonValueKind.Number &&
            OptionalProperty(combo, "currentIndex").GetInt32() == currentIndex &&
            RequiredString(combo, "currentText") == selection.ComboLabel &&
            OptionalProperty(combo, "hasMoreItems").ValueKind == JsonValueKind.False &&
            RequiredInt32(combo, "itemOffset") == 0 &&
            ComboListCloses(RequiredArray(combo, "items").EnumerateArray()
                .Select(item => RequiredString(item, "text")).ToArray(), selection)).Count();
        if (closing != 1)
        {
            throw new BridgeFactUnavailableException(code,
                "The Source panel's shader list does not close against the range inventory, so a repeated label cannot be resolved.",
                $"label={selection.ComboLabel}; occurrence={selection.ComboOccurrence}; matchingLists={closing}");
        }
        if (currentIndex != selection.ComboIndex)
        {
            throw new BridgeSchemaException(
                "The Source panel selected another shader with the same label.");
        }
    }

    /// <summary>
    /// The exact Shader Pipelines cells that, with the hash, identify one row
    /// regardless of how the Viewer's proxy currently sorts its rows.
    /// </summary>
    internal static string ShaderSourceRequiredCells(ShaderSourceSelection selection) =>
        JsonSerializer.Serialize(new object[]
        {
            new { column = 0, value = selection.Shader.Stage },
            new { column = 2, value = selection.Shader.Name },
            new { parentColumn = 2, value = selection.Shader.Pipeline ?? string.Empty },
        });

    private static EventKey VerifyShaderSourceSelection(JsonElement root, int? requestedOrdinal, string? requestedPath, ShaderSourceSelection selection)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "Shader source");
        var requestedHash = selection.Shader.Hash!;
        var requestedHashOccurrence = selection.Shader.HashOccurrence;
        if (!scope.TreePath.SequenceEqual(selection.Scope.TreePath) ||
            scope.EventRange != selection.Scope.EventRange ||
            scope.Description != selection.Scope.Description)
        {
            throw new BridgeSchemaException("Shader inventory and source returned different range identities.");
        }
        if (!RequiredBoolean(root, "modelSelectionMatchesTarget") ||
            !RequiredBoolean(root, "comboSelectionMatchesTarget") ||
            !RequiredBoolean(root, "modelSelectionTargetProviderReady"))
        {
            throw new BridgeSchemaException(
                "The final shader/source provider does not match the requested shader.");
        }

        var target = RequiredObject(root, "targetModelSelection");
        var targetParent = RequiredObject(root, "targetModelSelectionParent");
        var targetCells = RequiredArray(target, "cells");
        var parentCells = RequiredArray(targetParent, "cells");
        var targetHash = NormalizeShaderHash(ArrayText(targetCells, 3));
        var stage = ArrayText(targetCells, 0) ?? string.Empty;
        var shaderName = ArrayText(targetCells, 2) ?? string.Empty;
        var pipeline = ArrayText(parentCells, 2) ?? string.Empty;
        if (!requestedHash.Equals(targetHash, StringComparison.OrdinalIgnoreCase) ||
            !stage.Equals(selection.Shader.Stage, StringComparison.OrdinalIgnoreCase) ||
            shaderName != selection.Shader.Name || pipeline != (selection.Shader.Pipeline ?? string.Empty))
        {
            throw new BridgeSchemaException(
                "The selected shader identity is incomplete or differs from the request.");
        }

        var selector = RequiredObject(root, "modelSelector");
        if (RequiredString(selector, "kind") != "match" ||
            RequiredInt32(selector, "column") != 3 ||
            RequiredInt32(selector, "occurrence") != selection.SelectorOccurrence ||
            !requestedHash.Equals(
                RequiredString(selector, "value"),
                StringComparison.OrdinalIgnoreCase) ||
            !RequiredBoolean(selector, "requiredCellsValid") ||
            !SameRequiredCells(RequiredArray(selector, "requiredCells"),
                ShaderSourceRequiredCells(selection)))
        {
            throw new BridgeSchemaException(
                "The bridge shader selector differs from the request.");
        }

        var derivedShaderName = RequiredString(
            root, "comboSelectionDerivedShaderName");
        var derivedPipelineName = RequiredString(
            root, "comboSelectionDerivedPipelineName");
        var currentCombo = RequiredObject(root, "currentComboSelection");
        if (!shaderName.Equals(derivedShaderName, StringComparison.Ordinal) ||
            !pipeline.Equals(derivedPipelineName, StringComparison.Ordinal) ||
            !RequiredString(currentCombo, "text").Equals(
                pipeline.Length == 0 ? shaderName : $"{pipeline} - {shaderName}",
                StringComparison.Ordinal))
        {
            throw new BridgeSchemaException(
                "The Source panel shader identity differs from the selected shader.");
        }
        if (selection.VerifyComboList)
        {
            VerifyRepeatedComboSelection(root, currentCombo, selection);
        }

        return scope;
    }

    public static ShaderSourceValue ProjectShaderSource(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        ShaderSourceSelection selection,
        int cursor,
        int limit)
    {
        var scope = VerifyShaderSourceSelection(root, requestedOrdinal, requestedPath, selection);
        var requestedHash = selection.Shader.Hash!;
        var requestedHashOccurrence = selection.Shader.HashOccurrence;
        var stage = selection.Shader.Stage;
        var shaderName = selection.Shader.Name;
        var pipeline = selection.Shader.Pipeline ?? string.Empty;
        var targetHash = requestedHash;

        var sourceModels = new List<RawSourceView>();
        var rawIndex = 0;
        foreach (var model in RequiredArray(root, "models").EnumerateArray())
        {
            if (!RequiredString(model, "class").Equals(
                    "NV::SourceCorrelation::SourceModel",
                    StringComparison.Ordinal))
            {
                continue;
            }
            var export = RequiredObject(model, "export");
            ValidateCompleteModel(export, "Shader source");
            var nodes = RequiredArray(export, "nodes");
            var label = nodes.GetArrayLength() == 0
                ? string.Empty
                : CellText(nodes[0], 3) ?? string.Empty;
            sourceModels.Add(new(
                rawIndex++,
                RequiredString(model, "parentId"),
                SourceKind(label, model),
                0,
                label,
                export,
                HeadersByColumn(export),
                HasVisibleAttachedView(model)));
        }
        if (sourceModels.Count == 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.shader_source_unavailable",
                "The selected shader did not expose a SourceModel.");
        }

        // The Source panel retains providers of previously opened shaders, and
        // the shaders of one ray-tracing library share its hash. When the
        // Viewer reports which provider is on screen, only that one is eligible.
        var onScreenParents = sourceModels
            .Where(view => view.OnScreen)
            .Select(view => view.ParentId)
            .ToHashSet(StringComparer.Ordinal);
        var matchingParents = sourceModels
            .Where(view => onScreenParents.Count == 0 || onScreenParents.Contains(view.ParentId))
            .Where(view => SourceModelContainsHash(view.Export, requestedHash))
            .Select(view => view.ParentId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (matchingParents.Length == 0)
        {
            throw new BridgeFactNotFoundException(
                "trace.shader_source_unavailable",
                "No source provider contains the selected shader hash.");
        }
        if (matchingParents.Length != 1)
        {
            throw new BridgeSchemaException(
                "Multiple source providers contain the selected shader hash.");
        }

        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var targetViews = sourceModels
            .Where(view => view.ParentId == matchingParents[0])
            .OrderBy(view => SourceKindOrder(view.Kind))
            .ThenBy(view => view.RawIndex)
            .Select(view =>
            {
                var occurrence = occurrences.GetValueOrDefault(view.Kind);
                occurrences[view.Kind] = occurrence + 1;
                return view with { Occurrence = occurrence };
            })
            .ToArray();

        var viewFacts = new List<ShaderSourceViewFact>(targetViews.Length);
        foreach (var view in targetViews)
        {
            long attributedSamples = 0;
            var hasSampleValues = false;
            long instructionCount = 0;
            var hasInstructionCount = false;
            var addressRows = 0;
            foreach (var node in RequiredArray(view.Export, "nodes").EnumerateArray())
            {
                var samples = SourceSamples(node, view);
                attributedSamples = checked(attributedSamples + samples.Count);
                hasSampleValues |= samples.Availability == "available";
                if (TrySumSourceColumn(view, node, "Instruction Mix", out var rowInstructionCount))
                {
                    instructionCount = checked(instructionCount + rowInstructionCount);
                    hasInstructionCount = true;
                }
                if (SourceAddress(view.Kind, CellText(node, 2), CellText(node, 3))
                    is not null)
                {
                    addressRows++;
                }
            }

            var opcodeAvailable = view.Kind != "sass"
                ? "notApplicable"
                : SourceModelHasOpcodeText(view)
                    ? "available"
                    : "unavailableInViewerSku";
            viewFacts.Add(new(
                view.Kind,
                view.Occurrence,
                view.Label,
                RequiredInt32(view.Export, "totalCount"),
                attributedSamples,
                hasInstructionCount ? instructionCount : null,
                addressRows,
                opcodeAvailable,
                hasSampleValues ? "available" : "empty"));
        }

        // SASS rows carry their samples on correlated source lines. Without a PDB
        // that is one DXIL line per instruction group; with a PDB the Viewer adds
        // the HLSL line too, so each sample appears twice and no per-row total is
        // a self count. That view is reported instead of ranked.
        var dxilTotal = viewFacts.Where(view => view.Kind == "dxil")
            .Select(view => (long?)view.AttributedSampleCount).FirstOrDefault();
        if (dxilTotal is > 0 && targetViews.Any(view => view.Kind == "hlsl"))
        {
            for (var i = 0; i < viewFacts.Count; i++)
            {
                if (viewFacts[i].Kind == "sass" && viewFacts[i].AttributedSampleCount > dxilTotal)
                {
                    viewFacts[i] = viewFacts[i] with { SampleAvailability = "duplicatedAcrossCorrelatedSources" };
                }
            }
        }

        var total = targetViews.Sum(view => RequiredInt32(view.Export, "totalCount"));
        var page = new List<ShaderSourceRowFact>(Math.Min(limit, total));
        var sourceOrdinal = 0;
        foreach (var view in targetViews)
        {
            // An HLSL view lists every PDB source file; each starts with an
            // unnumbered row naming the file, and its lines follow.
            // With a PDB loaded, a DXIL view interleaves the HLSL line of the
            // instructions that follow it.
            string? currentFile = null;
            int? correlatedLine = null;
            foreach (var node in RequiredArray(view.Export, "nodes").EnumerateArray())
            {
                if (IsSourceFileHeader(view.Kind, node))
                {
                    currentFile = CellText(node, 3);
                }
                if (CorrelatedSourceLine(view.Kind, node) is { } line)
                {
                    correlatedLine = line;
                }
                if (sourceOrdinal >= cursor && page.Count < limit)
                {
                    page.Add(ProjectSourceRow(
                        node, view, sourceOrdinal, currentFile, correlatedLine));
                }
                sourceOrdinal++;
            }
        }
        int? nextCursor = cursor + page.Count < total
            ? cursor + page.Count
            : null;

        return new(
            scope,
            new(
                // Source selection uses a sorted proxy. Preserve the verified
                // inventory identity, not its unrelated visual row coordinate.
                selection.Shader.TreePath,
                stage,
                shaderName,
                targetHash!,
                requestedHashOccurrence,
                pipeline),
            viewFacts,
            targetViews.Any(view => view.Kind == "hlsl")
                ? "available"
                : "unavailable",
            new(
                page,
                cursor,
                limit,
                total,
                page.Count,
                nextCursor is not null,
                nextCursor));
    }

    private static readonly HashSet<string> RayTracingStages = new(StringComparer.Ordinal)
    {
        "Ray Generation", "Closest Hit", "Any Hit", "Miss", "Intersection", "Callable",
    };

    /// <summary>
    /// Resolves the exact inventory shader whose TraceRay call sites are read.
    /// RT Live State rows name only the exported function and its source file,
    /// so the function name plus the DXIL library hash must be unique in range.
    /// </summary>
    internal static ShaderProfileValue ResolveRtLiveStateShader(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        string stage,
        string hash,
        int occurrence)
    {
        var profile = ProjectShaderProfile(
            root, requestedOrdinal, requestedPath, stage, hash, occurrence);
        var key = profile.Shader.Key;
        if (!RayTracingStages.Contains(key.Stage))
        {
            throw new BridgeScopeUnsupportedException(
                "trace.rt_live_state_stage_unsupported",
                "RT Live State describes TraceRay call sites of ray-tracing shaders only.",
                $"stage={key.Stage}");
        }
        var inventory = ProjectRangeShaders(root, requestedOrdinal, requestedPath,
            hash, null, 0, int.MaxValue);
        if (inventory.Shaders.Items.Count(item => item.Key.Name == key.Name) != 1)
        {
            throw new BridgeFactUnavailableException(
                "trace.rt_live_state_identity_ambiguous",
                "Several shaders in this range share the function name and library hash; RT Live State rows cannot be attributed to one of them.",
                $"name={key.Name}; hash={key.Hash}");
        }
        return profile;
    }

    public static RtLiveStateValue ProjectRtLiveState(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        ShaderProfileValue shader,
        int cursor,
        int limit)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        RequireRangeGrainScope(scope, "RT Live State");
        if (!scope.TreePath.SequenceEqual(shader.Scope.TreePath) ||
            scope.EventRange != shader.Scope.EventRange ||
            scope.Description != shader.Scope.Description)
        {
            throw new BridgeSchemaException(
                "Shader inventory and RT Live State returned different range identities.");
        }
        if (root.TryGetProperty("panelActivationMatches", out var panel) &&
            panel.ValueKind != JsonValueKind.True)
        {
            throw new BridgeSchemaException("The RT Live State panel was not the active panel.");
        }

        var model = RequireModelOfClass(
            root,
            "NV::ShaderProfiler::UI::TraceRayLiveStateItemTreeModel",
            "RT Live State");
        var export = RequiredObject(model, "export");
        ValidateCompleteModel(export, "RT Live State");
        var headers = HeadersByColumn(export);
        foreach (var (column, header) in RtLiveStateHeaders)
        {
            if (!headers.TryGetValue(column, out var observed) || observed != header)
            {
                throw new BridgeSchemaException(
                    $"The RT Live State column {column} is not '{header}'.");
            }
        }
        // With a PDB loaded the Source Location becomes an HLSL file, so the
        // DXIL library location (IL Location) is what carries the hash.
        var hasIlLocation = headers.TryGetValue(RtIlLocationColumn, out var ilHeader);
        if (hasIlLocation && ilHeader != "IL Location")
        {
            throw new BridgeSchemaException(
                $"The RT Live State column {RtIlLocationColumn} is not 'IL Location'.");
        }

        var key = shader.Shader.Key;
        var sourceFile = $"dxil ({key.Hash![2..]})";
        var nodes = RequiredArray(export, "nodes").EnumerateArray().ToArray();
        var callSites = new List<RtCallSiteFact>();
        var rangeCallSites = 0;
        var index = 0;

        List<RtInlineFrame> Frames(IReadOnlyList<int> parentPath, int depth)
        {
            var frames = new List<RtInlineFrame>();
            while (index < nodes.Length && RequiredInt32(nodes[index], "depth") == depth &&
                RtFrame(nodes[index]) is { } frame)
            {
                RequireChildOf(nodes[index], parentPath, depth);
                frames.Add(frame);
                index++;
            }
            return frames;
        }

        while (index < nodes.Length)
        {
            var node = nodes[index];
            if (RequiredInt32(node, "depth") != 0)
            {
                throw new BridgeSchemaException(
                    "An RT Live State row is not nested under a call site.");
            }
            var name = CellText(node, 0) ?? string.Empty;
            var match = Regex.Match(name, @"^Callsite #(?<index>\d+) in (?<function>.+)$",
                RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                throw new BridgeSchemaException(
                    "An RT Live State top-level row is not a 'Callsite #N in <function>' row.");
            }
            rangeCallSites++;
            var function = match.Groups["function"].Value;
            var contexts = new List<RtCallingContextFact>();
            var path = RequiredInt32Array(node, "path");
            index++;
            while (index < nodes.Length && RequiredInt32(nodes[index], "depth") > 0)
            {
                var contextNode = nodes[index];
                RequireChildOf(contextNode, path, 1);
                var contextPath = RequiredInt32Array(contextNode, "path");
                index++;
                var contextFrames = Frames(contextPath, 2);
                var values = new List<RtLiveValueFact>();
                while (index < nodes.Length && RequiredInt32(nodes[index], "depth") == 2)
                {
                    var valueNode = nodes[index];
                    RequireChildOf(valueNode, contextPath, 2);
                    var valuePath = RequiredInt32Array(valueNode, "path");
                    index++;
                    var valueFrames = Frames(valuePath, 3);
                    if (valueFrames.Count != RequiredInt32(valueNode, "childCount"))
                    {
                        throw new BridgeSchemaException(
                            "An RT Live State live value does not close to its inline frames.");
                    }
                    values.Add(new(
                        RequiredInt32(valueNode, "ordinal"),
                        valuePath,
                        CellText(valueNode, 0) ?? string.Empty,
                        RtRowIndex(valueNode, "Live Value"),
                        RtLocation(valueNode, 1),
                        ToInt64(CellValue(valueNode, 2, "display")),
                        ToInt64(CellValue(valueNode, 3, "display")),
                        EmptyToNull(CellText(valueNode, 6)),
                        RtSamples(valueNode),
                        hasIlLocation ? RtLocation(valueNode, RtIlLocationColumn) : null,
                        valueFrames));
                }
                if (index < nodes.Length && RequiredInt32(nodes[index], "depth") > 1)
                {
                    throw new BridgeSchemaException("An RT Live State row has an unexpected nesting.");
                }
                if (contextFrames.Count + values.Count != RequiredInt32(contextNode, "childCount"))
                {
                    throw new BridgeSchemaException(
                        "An RT Live State calling context does not close to its live values.");
                }
                // The Viewer lists a context's live values in no stable order
                // between runs; order them by their own index.
                values.Sort((left, right) =>
                    Nullable.Compare(left.ValueIndex, right.ValueIndex) is var byIndex && byIndex != 0
                        ? byIndex
                        : left.RowOrdinal.CompareTo(right.RowOrdinal));
                contexts.Add(new(
                    RequiredInt32(contextNode, "ordinal"),
                    contextPath,
                    CellText(contextNode, 0) ?? string.Empty,
                    RtRowIndex(contextNode, "Calling Context"),
                    RtLocation(contextNode, 1),
                    ToInt64(CellValue(contextNode, 2, "display")),
                    ToInt64(CellValue(contextNode, 3, "display")),
                    EmptyToNull(CellText(contextNode, 6)),
                    RtSamples(contextNode),
                    values,
                    hasIlLocation ? RtLocation(contextNode, RtIlLocationColumn) : null,
                    contextFrames));
            }
            if (contexts.Count != RequiredInt32(node, "childCount"))
            {
                throw new BridgeSchemaException(
                    "An RT Live State call site does not close to its calling contexts.");
            }
            if (function != key.Name)
            {
                continue;
            }
            var location = RtLocation(node, 1);
            var ilLocation = hasIlLocation ? RtLocation(node, RtIlLocationColumn) : null;
            var identityLocation = ilLocation ?? location;
            if (identityLocation.File != sourceFile)
            {
                if (identityLocation.File is null ||
                    !Regex.IsMatch(identityLocation.File, @"^dxil \([0-9a-fA-F]{16}\)$",
                        RegexOptions.CultureInvariant))
                {
                    // Only a DXIL library location carries the hash that tells
                    // same-named exports of different libraries apart.
                    throw new BridgeFactUnavailableException(
                        "trace.rt_live_state_identity_unavailable",
                        "An RT Live State call site of this function has no DXIL library location, so it cannot be attributed to the requested shader hash.",
                        $"function={function}; location={identityLocation.Text}");
                }
                continue;
            }
            callSites.Add(new(
                callSites.Count,
                RequiredInt32(node, "ordinal"),
                path,
                name,
                int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture),
                function,
                location,
                ToInt64(CellValue(node, 2, "display")),
                ToInt64(CellValue(node, 3, "display")),
                EmptyToNull(CellText(node, 6)),
                RtSamples(node),
                contexts,
                ilLocation));
        }

        var total = callSites.Count;
        RtCallSiteFact[] page = cursor >= total
            ? []
            : callSites.Skip(cursor).Take(limit).ToArray();
        int? nextCursor = cursor + page.Length < total ? cursor + page.Length : null;
        return new(
            scope,
            key,
            sourceFile,
            total > 0 ? "available" : "empty",
            rangeCallSites,
            new(page, cursor, limit, total, page.Length, nextCursor is not null, nextCursor));
    }

    internal const int RtIlLocationColumn = 7;

    private static readonly (int Column, string Header)[] RtLiveStateHeaders =
    [
        (0, "Name"),
        (1, "Source Location"),
        (2, "Live State Bytes"),
        (3, "Live State Values"),
        (4, "Dependency-Attributed Samples"),
        (6, "Source Preview"),
    ];

    private static void RequireChildOf(JsonElement node, IReadOnlyList<int> parentPath, int depth)
    {
        var path = RequiredInt32Array(node, "path");
        if (RequiredInt32(node, "depth") != depth || path.Count != parentPath.Count + 1 ||
            !path.Take(parentPath.Count).SequenceEqual(parentPath))
        {
            throw new BridgeSchemaException("An RT Live State row has an unexpected parent.");
        }
    }

    private static int? RtRowIndex(JsonElement node, string prefix)
    {
        var name = CellText(node, 0) ?? string.Empty;
        var match = Regex.Match(name, $@"^{Regex.Escape(prefix)} #(?<index>\d+)$",
            RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            throw new BridgeSchemaException($"An RT Live State row is not a '{prefix} #N' row.");
        }
        return int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// An unnamed row whose location is "&#x2196; [k] - file:line": one inline
    /// caller frame of the preceding calling context or live value, listed by the
    /// Viewer only when shader debug information is loaded.
    /// </summary>
    private static RtInlineFrame? RtFrame(JsonElement node)
    {
        if (!string.IsNullOrEmpty(CellText(node, 0)))
        {
            return null;
        }
        var text = CellText(node, 1) ?? string.Empty;
        var match = Regex.Match(text, @"^↖ \[(?<index>\d+)\] - (?<location>.+)$",
            RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            throw new BridgeSchemaException("An unnamed RT Live State row is not an inline frame.");
        }
        return new(
            RequiredInt32(node, "ordinal"),
            int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture),
            ParseRtLocation(match.Groups["location"].Value, EmptyToNull(CellTooltipText(node, 1))),
            EmptyToNull(CellText(node, 6)));
    }

    private static RtLiveStateLocation RtLocation(JsonElement node, int column) =>
        ParseRtLocation(CellText(node, column) ?? string.Empty,
            EmptyToNull(CellTooltipText(node, column)));

    private static RtLiveStateLocation ParseRtLocation(string text, string? path)
    {
        var match = Regex.Match(text, @"^(?<file>.+):(?<line>\d+)$", RegexOptions.CultureInvariant);
        return match.Success &&
            int.TryParse(match.Groups["line"].Value, NumberStyles.None,
                CultureInfo.InvariantCulture, out var line)
            ? new(text, match.Groups["file"].Value, line, path)
            : new(text, null, null, path);
    }

    private static RtLiveStateSamples RtSamples(JsonElement node)
    {
        var value = CellValue(node, 4, "display");
        if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ||
            value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()))
        {
            return new("unavailable", null, []);
        }
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0)
        {
            return new("empty", 0, []);
        }
        var stalls = ProjectStalls(value);
        return new("available", stalls.Sum(stall => stall.SampleCount), stalls);
    }

    public static TraceAnalysisValue ProjectTraceAnalysis(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        int cursor,
        int limit)
    {
        var seedScope = ProjectVerifiedScope(
            root, requestedOrdinal, requestedPath);
        var targetAction = RequiredObject(root, "targetAction");
        if (RequiredString(targetAction, "text") != "Trace Analysis...")
        {
            throw new BridgeSchemaException(
                "The Viewer Trace Analysis action identity changed.");
        }

        var ranges = new List<TraceAnalysisRangeFact>();
        var annotations = new List<TraceAnalysisAnnotationFact>();
        var annotationOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var annotationSourceOrdinal = 0;
        var foundAnalysisModel = false;
        foreach (var model in RequiredArray(root, "models").EnumerateArray())
        {
            var modelClass = RequiredString(model, "class");
            var export = RequiredObject(model, "export");
            if (modelClass == "NV::WarpViz::MarkerTreeModel")
            {
                foundAnalysisModel = true;
                ValidateCompleteModel(export, "Trace Analysis ranges");
                var headers = HeadersByColumn(export);
                if (!headers.TryGetValue(0, out var rangeHeader) ||
                    rangeHeader != "Range" ||
                    !headers.TryGetValue(1, out var durationHeader) ||
                    durationHeader != "ms")
                {
                    throw new BridgeSchemaException(
                        "The Trace Analysis range columns changed.");
                }
                foreach (var node in RequiredArray(export, "nodes").EnumerateArray())
                {
                    var rangeName = CellText(node, 0) ?? string.Empty;
                    var issues = new List<TraceAnalysisIssueFact>(3);
                    for (var rank = 1; rank <= 3; rank++)
                    {
                        var column = rank + 3;
                        var name = EmptyToNull(CellText(node, column));
                        if (name is null)
                        {
                            continue;
                        }
                        issues.Add(new(
                            rank,
                            name,
                            IssueScorePercent(CellTooltipText(node, column))));
                    }
                    ranges.Add(new(
                        RequiredInt32(node, "ordinal"),
                        RequiredInt32Array(node, "path"),
                        FrameIndex(rangeName),
                        rangeName,
                        DecimalValue(CellText(node, 1)),
                        DecimalValue(CellText(node, 2), trimPercent: true),
                        EmptyToNull(CellText(node, 3)),
                        issues));
                }
            }
            else if (modelClass == "NV::WarpViz::AnnotationsTreeModel")
            {
                foundAnalysisModel = true;
                ValidateCompleteModel(export, "Trace Analysis annotations");
                foreach (var node in RequiredArray(export, "nodes").EnumerateArray())
                {
                    var valueElement = CellValue(node, 1, "display");
                    var value = ToSafeValue(valueElement);
                    var name = CellText(node, 0) ?? string.Empty;
                    var occurrence = annotationOccurrences.GetValueOrDefault(name);
                    annotationOccurrences[name] = occurrence + 1;
                    annotations.Add(new(
                        annotationSourceOrdinal++,
                        name,
                        occurrence,
                        value,
                        EmptyToNull(CellText(node, 2)),
                        EmptyToNull(CellText(node, 3)),
                        Availability(value)));
                }
            }
        }
        if (!foundAnalysisModel)
        {
            throw new BridgeFactNotFoundException(
                "trace.analysis_unavailable",
                "The Viewer did not expose a Trace Analysis result model.");
        }

        var total = ranges.Count;
        TraceAnalysisRangeFact[] page = cursor >= total
            ? []
            : ranges.Skip(cursor).Take(limit).ToArray();
        int? nextCursor = cursor + page.Length < total
            ? cursor + page.Length
            : null;
        var annotationAvailability = annotations.Any(annotation =>
            annotation.Availability == "available")
            ? "available"
            : "unavailable";
        return new(
            seedScope,
            new(
                page,
                cursor,
                limit,
                total,
                page.Length,
                nextCursor is not null,
                nextCursor),
            annotationAvailability,
            annotationAvailability == "available" ? annotations : []);
    }

    private static ShaderSourceRowFact ProjectSourceRow(
        JsonElement node,
        RawSourceView view,
        int sourceOrdinal,
        string? sourceFile = null,
        int? correlatedLine = null)
    {
        var rowOrdinal = RequiredInt32(node, "ordinal");
        var sourceText = EmptyToNull(CellText(node, 3));
        var address = SourceAddress(view.Kind, CellText(node, 2), sourceText);
        var lineNumber = SourceLineNumber(
            view.Kind, CellText(node, 0), CellText(node, 2), address);
        var correlatedHere = CorrelatedSourceLine(view.Kind, node);
        if (correlatedHere is not null)
        {
            lineNumber = correlatedHere;
        }
        var rowKind = IsSourceFileHeader(view.Kind, node)
            ? "fileHeader"
            : correlatedHere is not null
                ? "correlatedSource"
                : SourceRowKind(view.Kind, rowOrdinal, sourceText, address, lineNumber);
        var samples = SourceSamples(node, view);
        var stalls = samples.Stalls;

        long? instructionCount = null;
        if (TrySumSourceColumn(view, node, "Instruction Mix", out var instructionTotal))
        {
            instructionCount = instructionTotal;
        }

        long? dependencySamples = null;
        if (TrySumSourceColumn(view, node, "Dependency-Attributed Samples", out var dependencyTotal))
        {
            dependencySamples = dependencyTotal;
        }

        var liveRegistersColumn = view.Headers
            .Where(pair => pair.Value == "Live Registers")
            .Select(pair => (int?)pair.Key)
            .FirstOrDefault();
        return new(
            sourceOrdinal,
            view.Kind,
            view.Occurrence,
            rowOrdinal,
            RequiredInt32Array(node, "path"),
            rowKind,
            lineNumber,
            address,
            sourceText,
            samples.Count,
            instructionCount,
            dependencySamples,
            liveRegistersColumn is null
                ? null
                : ToInt32(CellValue(node, liveRegistersColumn.Value, "display")),
            HeaderValue(view, node, "Pipe"),
            HeaderValue(view, node, "Family"),
            HeaderValue(view, node, "Operation"),
            stalls,
            samples.Availability,
            view.Kind == "hlsl" ? sourceFile : null,
            InclusiveSamples(view, node),
            view.Kind == "dxil" && rowKind == "sourceLine" ? correlatedLine : null);
    }

    /// <summary>
    /// A DXIL row without its own line number but with an HLSL line number in
    /// column 2 is an interleaved HLSL line (present when a PDB is loaded). Its
    /// samples repeat those of the instructions below it, so they are inclusive,
    /// never self samples.
    /// </summary>
    private static int? CorrelatedSourceLine(string kind, JsonElement node)
    {
        if (kind != "dxil" || !string.IsNullOrWhiteSpace(CellText(node, 0)))
        {
            return null;
        }
        // The Viewer right-aligns the HLSL line number; zero-padded hex is an
        // address, never a line.
        var text = CellText(node, 2) ?? string.Empty;
        return Regex.IsMatch(text, @"^\s*[1-9][0-9]{0,8}$", RegexOptions.CultureInvariant) &&
            int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var line)
            ? line
            : null;
    }

    /// <summary>
    /// The HLSL view's "Total Samples" also counts samples of callees inlined at
    /// the line, so it overlaps other rows; only "Samples" sums to the view total.
    /// </summary>
    private static long? InclusiveSamples(RawSourceView view, JsonElement node)
    {
        var header = CorrelatedSourceLine(view.Kind, node) is not null ? "Samples" : "Total Samples";
        var column = view.Headers.Where(pair => pair.Value == header)
            .Select(pair => (int?)pair.Key).FirstOrDefault();
        return column is not null &&
            TrySumIntegerArray(CellValue(node, column.Value, "display"), out var total)
            ? total
            : null;
    }

    private static bool IsSourceFileHeader(string kind, JsonElement node) =>
        kind == "hlsl" &&
        string.IsNullOrEmpty(CellText(node, 0)) &&
        string.IsNullOrEmpty(CellText(node, 2)) &&
        !string.IsNullOrEmpty(CellText(node, 3));

    private static (long Count, string Availability, IReadOnlyList<ShaderStallFact> Stalls) SourceSamples(
        JsonElement node,
        RawSourceView view)
    {
        // DXIL and SASS views carry "Samples" in column 4; the HLSL view puts the
        // inclusive "Total Samples" there and the self "Samples" in column 5.
        var samplesColumn = view.Headers.Where(pair => pair.Value == "Samples")
            .Select(pair => (int?)pair.Key).FirstOrDefault() ?? 4;
        if (CorrelatedSourceLine(view.Kind, node) is not null)
        {
            return (0, "notApplicable", []);
        }
        var value = CellValue(node, samplesColumn, "display");
        // Ray-tracing SASS has a header for each generated continuation function,
        // and an HLSL view one per source file. Only structural headers may omit
        // attribution; instructions and source lines still fail closed.
        if ((RequiredInt32(node, "ordinal") == 0 || IsSourceFunctionHeader(node) ||
                IsSourceFileHeader(view.Kind, node)) &&
            value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return (0, "notApplicable", []);
        }
        if (value.ValueKind == JsonValueKind.String && value.GetString() == string.Empty)
        {
            return (0, "empty", []);
        }
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0)
        {
            return (0, "empty", []);
        }
        var stalls = ProjectStalls(value);
        return (stalls.Sum(stall => stall.SampleCount), "available", stalls);
    }

    private static bool IsSourceFunctionHeader(JsonElement node) =>
        string.IsNullOrEmpty(CellText(node, 0)) &&
        string.IsNullOrEmpty(CellText(node, 2)) &&
        CellText(node, 3)?.StartsWith("SASS - ", StringComparison.Ordinal) == true;

    private static bool TrySumSourceColumn(RawSourceView view, JsonElement node, string header, out long total)
    {
        foreach (var pair in view.Headers)
        {
            if (pair.Value == header)
            {
                return TrySumIntegerArray(CellValue(node, pair.Key, "display"), out total);
            }
        }
        total = 0;
        return false;
    }

    private static readonly string[] StallReasons =
    [
        "Selected",
        "Not Selected",
        "Thread Barrier",
        "Sleep",
        "Branch Resolving",
        "Wait",
        "No Instructions",
        "Dispatch Stall",
        "Math Pipe Throttle",
        "Short Scoreboard",
        "MIO Throttle",
        "Drain",
        "Memory Barrier",
        "Long Scoreboard",
        "Texture Throttle",
        "LG Throttle",
        "Miscellaneous",
    ];

    private static ShaderStallBreakdownFact ProjectShaderStallBreakdown(JsonElement element)
    {
        RequiredSampleCount(element, "shader stall breakdown");
        // A scalar establishes a sample total, not its distribution. Empty
        // vectors and seventeen observed zero buckets are different states.
        if (element.ValueKind != JsonValueKind.Array)
        {
            return new("unavailable", []);
        }
        if (element.GetArrayLength() == 0)
        {
            return new("empty", []);
        }
        if (element.GetArrayLength() != StallReasons.Length)
        {
            return new("unknown", []);
        }
        return new("available", element.EnumerateArray()
            .Select((value, ordinal) => new ShaderStallBucketFact(
                ordinal, StallReasons[ordinal], ToInt64(value)!.Value))
            .ToArray());
    }

    private static IReadOnlyList<ShaderStallFact> ProjectStalls(
        JsonElement element)
    {
        RequiredSampleCount(element, "sample attribution");
        var values = new List<(int Index, long Count)>();
        if (element.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var value in element.EnumerateArray())
            {
                if (index >= StallReasons.Length)
                {
                    throw new BridgeSchemaException(
                        "A shader-source sample vector has an unknown stall layout.");
                }
                var count = ToInt64(value);
                if (count is > 0)
                {
                    values.Add((index, count.Value));
                }
                index++;
            }
        }
        else
        {
            var count = ToInt64(element);
            if (count is > 0)
            {
                values.Add((0, count.Value));
            }
        }

        return values
            .OrderByDescending(value => value.Count)
            .ThenBy(value => value.Index)
            .Select((value, index) => new ShaderStallFact(
                index + 1,
                StallReasons[value.Index],
                value.Count))
            .ToArray();
    }

    private static bool TrySumIntegerArray(JsonElement element, out long total)
    {
        total = 0;
        if (element.ValueKind == JsonValueKind.Array)
        {
            if (element.GetArrayLength() == 0)
            {
                return false;
            }
            foreach (var value in element.EnumerateArray())
            {
                var number = ToInt64(value);
                if (number is null)
                {
                    return false;
                }
                total = checked(total + number.Value);
            }
            return true;
        }

        var scalar = ToInt64(element);
        if (scalar is null)
        {
            return false;
        }
        total = scalar.Value;
        return true;
    }

    /// <summary>
    /// The Source panel's tables are attached only to the current provider's
    /// models; retained providers have none. The tables may report themselves
    /// not visible (for example after another profiler panel was active), so
    /// the attachment, not visibility, identifies the displayed provider.
    /// </summary>
    private static bool HasVisibleAttachedView(JsonElement model) =>
        model.TryGetProperty("attachedViews", out var views) &&
        views.ValueKind == JsonValueKind.Array &&
        views.EnumerateArray().Any(view =>
            view.TryGetProperty("viewClass", out var viewClass) &&
            viewClass.ValueKind == JsonValueKind.String &&
            viewClass.GetString() == "NV::UI::TableView");

    private static bool SourceModelContainsHash(
        JsonElement export,
        string shaderHash)
    {
        var sourceToken = shaderHash.StartsWith(
            "0x", StringComparison.OrdinalIgnoreCase)
            ? shaderHash[2..]
            : shaderHash;
        foreach (var node in RequiredArray(export, "nodes").EnumerateArray())
        {
            if (CellText(node, 3)?.Contains(
                    sourceToken, StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
        }
        return false;
    }

    private static string SourceKind(string label, JsonElement model)
    {
        // The Source panel names each view's table ".HLSL.FrozenTableView",
        // ".DXIL.FrozenTableView", and so on. The HLSL view's first row is an
        // arbitrary PDB file name, so the view name decides when it is present.
        if (model.TryGetProperty("attachedViews", out var views) &&
            views.ValueKind == JsonValueKind.Array)
        {
            foreach (var view in views.EnumerateArray())
            {
                var name = view.TryGetProperty("viewObjectName", out var value) &&
                    value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
                if (name.StartsWith(".HLSL.", StringComparison.Ordinal)) return "hlsl";
                if (name.StartsWith(".DXIL.", StringComparison.Ordinal)) return "dxil";
                if (name.StartsWith(".SASS.", StringComparison.Ordinal)) return "sass";
            }
        }
        return SourceKind(label);
    }

    private static string SourceKind(string label)
    {
        if (label.StartsWith("dxil (", StringComparison.OrdinalIgnoreCase))
        {
            return "dxil";
        }
        if (label.StartsWith("SASS", StringComparison.OrdinalIgnoreCase))
        {
            return "sass";
        }
        if (label.StartsWith("HLSL", StringComparison.OrdinalIgnoreCase) ||
            label.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase) ||
            label.EndsWith(".hlsli", StringComparison.OrdinalIgnoreCase))
        {
            return "hlsl";
        }
        return "source";
    }

    private static int SourceKindOrder(string kind) => kind switch
    {
        "hlsl" => 0,
        "dxil" => 1,
        "sass" => 2,
        _ => 3,
    };

    private static string? SourceAddress(
        string kind,
        string? column2,
        string? sourceText)
    {
        if (kind != "sass")
        {
            return null;
        }
        var candidate = column2?.Trim();
        if (string.IsNullOrWhiteSpace(candidate) ||
            !Regex.IsMatch(
                candidate,
                "^[0-9a-fA-F]{8,16}$",
                RegexOptions.CultureInvariant))
        {
            return null;
        }
        return $"0x{candidate.ToLowerInvariant()}";
    }

    private static int? SourceLineNumber(
        string kind,
        string? column0,
        string? column2,
        string? address)
    {
        var candidate = kind == "sass" && address is null
            ? column2
            : column0;
        return int.TryParse(
            candidate?.Trim(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var line) && line >= 0
            ? line
            : null;
    }

    private static string SourceRowKind(
        string kind,
        int rowOrdinal,
        string? sourceText,
        string? address,
        int? lineNumber)
    {
        if (rowOrdinal == 0)
        {
            return "viewHeader";
        }
        if (sourceText?.TrimStart().StartsWith("//", StringComparison.Ordinal) == true)
        {
            return "correlationHeader";
        }
        if (address is not null)
        {
            return "instructionAddress";
        }
        if (lineNumber is not null)
        {
            return kind == "sass" ? "correlatedSource" : "sourceLine";
        }
        return sourceText is null ? "empty" : "annotation";
    }

    private static string? HeaderValue(
        RawSourceView view,
        JsonElement node,
        string header)
    {
        var column = view.Headers
            .Where(pair => pair.Value == header)
            .Select(pair => (int?)pair.Key)
            .FirstOrDefault();
        return column is null
            ? null
            : EmptyToNull(CellText(node, column.Value));
    }

    private static bool SourceModelHasOpcodeText(RawSourceView view)
    {
        foreach (var node in RequiredArray(view.Export, "nodes").EnumerateArray())
        {
            if (HeaderValue(view, node, "Pipe") is not null ||
                HeaderValue(view, node, "Family") is not null ||
                HeaderValue(view, node, "Operation") is not null)
            {
                return true;
            }
        }
        return false;
    }

    private static int? FrameIndex(string rangeName)
    {
        var match = Regex.Match(
            rangeName,
            @"^Frame\s+(?<index>\d+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success &&
            int.TryParse(
                match.Groups["index"].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var index)
            ? index
            : null;
    }

    private static decimal? DecimalValue(
        string? text,
        bool trimPercent = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var normalized = trimPercent
            ? text.Trim().TrimEnd('%')
            : text.Trim();
        return decimal.TryParse(
            normalized,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var value)
            ? value
            : null;
    }

    private static decimal? IssueScorePercent(string? tooltip)
    {
        if (string.IsNullOrWhiteSpace(tooltip))
        {
            return null;
        }
        var match = Regex.Match(
            tooltip,
            @"^\s*\[(?<score>\d+(?:\.\d+)?)%\]",
            RegexOptions.CultureInvariant);
        return match.Success
            ? DecimalValue(match.Groups["score"].Value)
            : null;
    }

    private static EventKey ProjectVerifiedScope(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath)
    {
        if (!RequiredBoolean(root, "selectionMatchesTarget"))
        {
            throw new BridgeSchemaException(
                "The final Viewer selection does not match the requested event.");
        }
        if (!RequiredBoolean(root, "metricsStable"))
        {
            throw new BridgeSchemaException(
                "The selected range metrics did not stabilize.");
        }
        if (root.TryGetProperty("settleTimedOut", out var settleTimedOut) &&
            settleTimedOut.ValueKind == JsonValueKind.True)
        {
            throw new BridgeSchemaException(
                "The selected range reached the settle timeout.");
        }

        var selector = RequiredObject(root, "eventSelector");
        var selectorKind = RequiredString(selector, "kind");
        if (requestedOrdinal is not null)
        {
            if (selectorKind != "ordinal" ||
                RequiredInt32(selector, "value") != requestedOrdinal.Value)
            {
                throw new BridgeSchemaException(
                    "The bridge event ordinal differs from the request.");
            }
        }
        else
        {
            var bridgePath = requestedPath!.Replace('.', '/');
            if (selectorKind != "path" ||
                RequiredString(selector, "value") != bridgePath)
            {
                throw new BridgeSchemaException(
                    "The bridge event path differs from the request.");
            }
        }

        var target = RequiredObject(root, "targetSelection");
        var current = RequiredObject(root, "currentSelection");
        var targetPath = RequiredInt32Array(target, "path");
        var currentPath = RequiredInt32Array(current, "path");
        if (!targetPath.SequenceEqual(currentPath))
        {
            throw new BridgeSchemaException(
                "The observed selection path differs from the target path.");
        }
        if (requestedPath is not null &&
            !targetPath.SequenceEqual(requestedPath.Split('.').Select(int.Parse)))
        {
            throw new BridgeSchemaException(
                "The observed selection path differs from the requested path.");
        }

        var cells = RequiredArray(target, "cells");
        return new(
            requestedOrdinal,
            targetPath,
            ArrayText(cells, 1),
            ArrayText(cells, 0) ?? string.Empty);
    }

    /// <summary>
    /// The Viewer Event List reports an event range as either a single command index ("1606")
    /// or an inclusive span ("1606 - 2474"). Only a span is a pass/marker range whose
    /// PC-sampling denominator is trustworthy. A single command index is a draw/dispatch/barrier
    /// scope, which capability matrix SCP-002 records as unsupported: the observed sample
    /// denominator expands beyond the selected command, so a returned value would look ordinary
    /// while meaning something else.
    /// </summary>
    private static void RequireRangeGrainScope(EventKey scope, string factFamily)
    {
        var eventRange = scope.EventRange?.Trim();
        if (string.IsNullOrEmpty(eventRange))
        {
            throw new BridgeSchemaException(
                "The selected event has no event range, so its scope grain is unknown.");
        }
        if (eventRange.Contains('-', StringComparison.Ordinal))
        {
            return;
        }
        throw new BridgeScopeUnsupportedException(
            "trace.unsupported_draw_scope",
            $"{factFamily} requires a pass/marker range scope.",
            $"eventRange={eventRange}; description={scope.Description}; " +
            "a single command scope has no reliable PC-sampling denominator (SCP-002)");
    }

    /// <summary>
    /// Classifies a range row by whether the Viewer names it after a D3D12 API
    /// object/call or after the caller's own marker. This is a naming fact, not
    /// a judgement about which rows matter; both grains are returned.
    /// </summary>
    /// <summary>
    /// Selects one model by class from a bridge response. A single request may
    /// carry several models when the caller amortizes one event selection
    /// across fact families, so the projection addresses its own model by name
    /// rather than assuming it is alone.
    /// </summary>
    private static JsonElement RequireModelOfClass(
        JsonElement root,
        string className,
        string factFamily)
    {
        var models = RequiredArray(root, "models");
        JsonElement? found = null;
        foreach (var model in models.EnumerateArray())
        {
            if (RequiredString(model, "class") != className)
            {
                continue;
            }
            if (found is not null)
            {
                throw new BridgeSchemaException(
                    $"Observed more than one {factFamily} model.");
            }
            found = model;
        }
        return found ?? throw new BridgeSchemaException(
            $"Expected one {factFamily} model, observed {models.GetArrayLength()} models " +
            "with no matching class.");
    }

    private static void ValidateCompleteModel(JsonElement export, string name)
    {
        if (!RequiredBoolean(export, "totalCountExact"))
        {
            throw new BridgeSchemaException($"{name} totalCount is not exact.");
        }
        if (RequiredBoolean(export, "truncated"))
        {
            throw new BridgeSchemaException($"{name} raw projection is truncated.");
        }
        var returned = RequiredInt32(export, "returnedCount");
        var total = RequiredInt32(export, "totalCount");
        if (returned != total)
        {
            throw new BridgeSchemaException(
                $"{name} returnedCount {returned} does not close to totalCount {total}.");
        }
    }

    private static Dictionary<int, string> HeadersByColumn(JsonElement export)
    {
        var headers = new Dictionary<int, string>();
        foreach (var header in RequiredArray(export, "headers").EnumerateArray())
        {
            headers.Add(
                RequiredInt32(header, "column"),
                RequiredString(header, "display"));
        }
        return headers;
    }

    private static Dictionary<int, int> OccurrencesByColumn(
        IReadOnlyDictionary<int, string> headers)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new Dictionary<int, int>();
        foreach (var pair in headers.OrderBy(pair => pair.Key))
        {
            var occurrence = counts.GetValueOrDefault(pair.Value);
            counts[pair.Value] = occurrence + 1;
            result[pair.Key] = occurrence;
        }
        return result;
    }

    private static JsonElement CellValue(
        JsonElement node,
        int column,
        string property)
    {
        foreach (var cell in RequiredArray(node, "cells").EnumerateArray())
        {
            if (RequiredInt32(cell, "column") == column)
            {
                return OptionalProperty(cell, property);
            }
        }
        return default;
    }

    private static string? CellText(JsonElement node, int column) =>
        ElementText(CellValue(node, column, "display"));

    private static string? CellTooltipText(JsonElement node, int column) =>
        ElementText(CellValue(node, column, "tooltip"));

    private static string? ArrayText(JsonElement array, int index) =>
        index >= 0 && index < array.GetArrayLength()
            ? ElementText(array[index])
            : null;

    private static string? ElementText(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False =>
                element.GetRawText(),
            _ => element.ToString(),
        };

    private static object? ToSafeValue(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when element.TryGetInt64(out var integer) => integer,
            JsonValueKind.Number when element.TryGetDecimal(out var number) => number,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.Array => element.EnumerateArray().Select(ToSafeValue).ToArray(),
            _ => element.ToString(),
        };

    private static string? NormalizeShaderHash(string? value) =>
        value is { Length: 18 } &&
        value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? value.ToLowerInvariant()
            : null;

    private static bool IsUnattributedSampleSummary(
        JsonElement node,
        string stage,
        string name,
        string? hash) =>
        hash is null &&
        stage == "Unattributed" &&
        name == "Samples" &&
        (CellTooltipText(node, 0)?.Contains(
            "Samples not associated with any known shader",
            StringComparison.Ordinal) ?? false);

    private static long RequiredSampleCount(JsonElement element, string field)
    {
        if (element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new BridgeFactUnavailableException("trace.shader_samples_absent",
                $"The Viewer did not expose {field}; no zero sample count can be inferred.", field);
        }
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (string.IsNullOrWhiteSpace(text) || text is "--" or "N/A")
            {
                throw new BridgeFactUnavailableException(
                    string.IsNullOrWhiteSpace(text) ? "trace.shader_samples_empty" : "trace.shader_samples_unavailable",
                    $"The Viewer exposed no numeric {field}; no zero sample count can be inferred.", field);
            }
        }
        try
        {
            var values = element.ValueKind == JsonValueKind.Array
                ? element.EnumerateArray().ToArray() : [element];
            long total = 0;
            foreach (var item in values)
            {
                var count = ToInt64(item);
                if (count is null or < 0)
                {
                    throw new BridgeSchemaException($"The Viewer exposed invalid {field}; expected non-negative integers.");
                }
                total = checked(total + count.Value);
            }
            return total;
        }
        catch (OverflowException)
        {
            throw new BridgeSchemaException($"The Viewer {field} exceed the supported integer range.");
        }
    }

    private static bool IsEmptyUnnamedMetricView(
        JsonElement export,
        IReadOnlyDictionary<int, string> headers,
        bool catalogOnly)
    {
        if (headers.Count != 0)
        {
            return false;
        }
        if (!export.TryGetProperty("emptyModel", out var emptyModel) ||
            emptyModel.ValueKind != JsonValueKind.True)
        {
            return false;
        }
        var rowCount = catalogOnly
            ? RequiredInt32(export, "rowCount")
            : RequiredInt32(export, "totalCount");
        if (rowCount != 0)
        {
            return false;
        }
        return !export.TryGetProperty("nodes", out var nodes) ||
            (nodes.ValueKind == JsonValueKind.Array && nodes.GetArrayLength() == 0);
    }

    private static (long? Count, string Availability) ProjectDependencySamples(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String &&
            string.Equals(element.GetString()?.Trim(), "...", StringComparison.Ordinal))
        {
            return (null, "pending");
        }
        return (
            RequiredSampleCount(element, "shader dependency-attributed samples"),
            SampleCountAvailability(element));
    }

    private static string SampleCountAvailability(JsonElement element) =>
        element.ValueKind == JsonValueKind.Array && element.GetArrayLength() == 0 ? "empty" : "available";

    private static int? ToInt32(JsonElement element)
    {
        var value = ToInt64(element);
        return value is >= int.MinValue and <= int.MaxValue ? (int)value.Value : null;
    }

    private static long? ToInt64(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number &&
            element.TryGetInt64(out var number))
        {
            return number;
        }
        if (element.ValueKind != JsonValueKind.String)
        {
            return null;
        }
        var text = element.GetString()?.Trim().Replace(",", string.Empty);
        return long.TryParse(
            text,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out number)
            ? number
            : null;
    }

    private static int? StaticInstructionCount(string tooltip)
    {
        var match = Regex.Match(
            tooltip,
            @"^\s*(?<count>[\d,]+)\s+-\s+Total Instructions",
            RegexOptions.CultureInvariant);
        return match.Success &&
            int.TryParse(
                match.Groups["count"].Value.Replace(",", string.Empty),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var count)
            ? count
            : null;
    }

    private static IReadOnlyList<ShaderInstructionCategoryFact> ParseInstructionMix(
        string tooltip)
    {
        var result = new List<ShaderInstructionCategoryFact>();
        foreach (var line in tooltip.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(" - ", StringSplitOptions.None);
            if (parts.Length < 3)
            {
                continue;
            }
            var countMatch = Regex.Match(
                parts[0],
                @"\((?<count>[\d,]+)\)",
                RegexOptions.CultureInvariant);
            if (!countMatch.Success ||
                !long.TryParse(
                    countMatch.Groups["count"].Value.Replace(",", string.Empty),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out var count))
            {
                continue;
            }
            result.Add(new(
                parts[1].Trim(),
                string.Join(" - ", parts.Skip(2)).Trim(),
                count));
        }
        return result;
    }

    private static string? FirstStallReason(string? tooltip)
    {
        if (string.IsNullOrWhiteSpace(tooltip))
        {
            return null;
        }
        var firstLine = tooltip.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return null;
        }
        var separator = firstLine.IndexOf(" - ", StringComparison.Ordinal);
        return separator > 0 ? firstLine[..separator].Trim() : firstLine;
    }

    private static string? MissingPdb(string tooltip)
    {
        var match = Regex.Match(
            tooltip,
            @"debug symbols:\s*(?<pdb>[^<]+?\.pdb)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["pdb"].Value.Trim() : null;
    }

    private static string? AverageWarpLatency(string? tooltip)
    {
        if (string.IsNullOrWhiteSpace(tooltip))
        {
            return null;
        }
        var match = Regex.Match(
            tooltip,
            @"Average:\s*(?<value>[^<]+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Groups["value"].Value.Trim() : null;
    }

    private static string SafeValueKind(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Undefined => "absent",
            JsonValueKind.Null => "null",
            JsonValueKind.String => "string",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Number when element.TryGetInt64(out _) => "integer",
            JsonValueKind.Number => "number",
            JsonValueKind.Array => "list",
            _ => "opaque",
        };

    private static string Availability(object? value)
    {
        if (value is null)
        {
            return "absent";
        }
        if (value is string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "absent";
            }
            if (text is "--" or "N/A")
            {
                return "unavailable";
            }
        }
        return "available";
    }

    private static string? UnitFromHeader(string header)
    {
        if (header.EndsWith('%'))
        {
            return "%";
        }
        if (header.Equals("GB/s", StringComparison.OrdinalIgnoreCase))
        {
            return "GB/s";
        }
        if (header.Equals("Bytes", StringComparison.OrdinalIgnoreCase))
        {
            return "bytes";
        }
        return null;
    }

    private static DisplayDurationValue ParseDuration(string? display)
    {
        if (string.IsNullOrWhiteSpace(display))
        {
            return new(display, null, "absent");
        }
        var match = DurationPattern.Match(display);
        if (!match.Success || !decimal.TryParse(
                match.Groups["value"].Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var value))
        {
            return new(display, null, "unparsedDisplay");
        }

        var milliseconds = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "ns" => value / 1_000_000m,
            "us" or "µs" or "μs" => value / 1_000m,
            "ms" => value,
            "s" => value * 1_000m,
            _ => throw new InvalidOperationException("Unreachable duration unit."),
        };
        return new(
            display,
            milliseconds,
            match.Groups["bound"].Success
                ? "upperBoundDisplay"
                : "parsedDisplay");
    }

    private static int CompareDurationOrder(
        FindRangeCandidate left,
        FindRangeCandidate right)
    {
        var leftValid = left.Duration.Milliseconds is not null;
        var rightValid = right.Duration.Milliseconds is not null;
        if (leftValid != rightValid)
        {
            return leftValid ? -1 : 1;
        }
        if (leftValid)
        {
            var duration = right.Duration.Milliseconds!.Value.CompareTo(
                left.Duration.Milliseconds!.Value);
            if (duration != 0)
            {
                return duration;
            }
        }
        return left.Range.Key.PreorderOrdinal!.Value.CompareTo(
            right.Range.Key.PreorderOrdinal!.Value);
    }

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string PathKey(IEnumerable<int> path) =>
        string.Join('.', path.Select(value =>
            value.ToString(CultureInfo.InvariantCulture)));

    private static JsonElement RequiredObject(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Object)
        {
            throw new BridgeSchemaException($"Required object '{name}' is missing.");
        }
        return value;
    }

    private static IReadOnlyList<string> RequiredStringArray(
        JsonElement parent,
        string name)
    {
        var array = RequiredArray(parent, name);
        var result = new List<string>(array.GetArrayLength());
        foreach (var value in array.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String)
            {
                throw new BridgeSchemaException(
                    $"Required string array '{name}' contains a non-string value.");
            }
            result.Add(value.GetString()!);
        }
        return result;
    }

    private static JsonElement RequiredArray(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Array)
        {
            throw new BridgeSchemaException($"Required array '{name}' is missing.");
        }
        return value;
    }

    private static JsonElement OptionalProperty(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) ? value : default;

    private static string? OptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind == JsonValueKind.Null ||
            value.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new BridgeSchemaException(
                $"Property '{name}' is not a string.");
        }
        return value.GetString();
    }

    private static string RequiredString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            throw new BridgeSchemaException($"Required string '{name}' is missing.");
        }
        return value.GetString()!;
    }

    private static int RequiredInt32(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var number))
        {
            throw new BridgeSchemaException($"Required integer '{name}' is missing.");
        }
        return number;
    }

    private static bool RequiredBoolean(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new BridgeSchemaException($"Required boolean '{name}' is missing.");
        }
        return value.GetBoolean();
    }

    private static IReadOnlyList<int> RequiredInt32Array(JsonElement parent, string name)
    {
        var array = RequiredArray(parent, name);
        var values = new List<int>(array.GetArrayLength());
        foreach (var item in array.EnumerateArray())
        {
            if (!item.TryGetInt32(out var number) || number < 0)
            {
                throw new BridgeSchemaException(
                    $"Array '{name}' contains an invalid row index.");
            }
            values.Add(number);
        }
        return values;
    }

    private sealed record RawMetricTable(
        string Name,
        int Occurrence,
        int RawIndex,
        JsonElement Export,
        IReadOnlyDictionary<int, string> Headers);

    private sealed record RawSourceView(
        int RawIndex,
        string ParentId,
        string Kind,
        int Occurrence,
        string Label,
        JsonElement Export,
        IReadOnlyDictionary<int, string> Headers,
        bool OnScreen = false);
}
