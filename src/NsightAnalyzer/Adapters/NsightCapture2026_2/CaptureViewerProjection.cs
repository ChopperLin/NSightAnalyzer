using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal sealed class CaptureViewerSchemaException(string message) : Exception(message);

internal static class CaptureViewerProjection
{
    private static readonly Regex EventRangePattern = new(
        @"^\s*(?<start>\d+)\s*-\s*(?<end>\d+)\s*$",
        RegexOptions.CultureInvariant);

    public static CaptureEventOutlineValue ProjectOutline(
        JsonElement root,
        int requestedCursor,
        int requestedLimit)
    {
        var export = RequiredObject(root, "eventTree");
        if (RequiredInt32(export, "offset") != requestedCursor ||
            RequiredInt32(export, "limit") != requestedLimit)
        {
            throw new CaptureViewerSchemaException(
                "The capture event page does not match the requested cursor and limit.");
        }
        RequireColumns(export, [0, 1, 4]);
        RequireHeaders(export, (0, "Description"), (1, "Event"), (4, "Object"));
        if (RequiredInt32(export, "maxDepth") != 64 ||
            RequiredBoolean(export, "includeItemData") ||
            !RequiredBoolean(export, "totalCountExact"))
        {
            throw new CaptureViewerSchemaException(
                "The capture event tree was not exported through the pinned bounded projection.");
        }

        var nodes = RequiredArray(export, "nodes");
        var facts = new List<CaptureEventOutlineFact>(nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            var rawDescription = CellText(node, 0) ?? string.Empty;
            var (start, end) = ParseEventSpan(CellValue(node, 1, "display"));
            var depth = RequiredInt32(node, "depth");
            var childCount = RequiredInt32(node, "childCount");
            var name = EventName(rawDescription);
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new CaptureViewerSchemaException(
                    "A capture event tree node has no semantic name.");
            }
            var rawObject = EmptyToNull(CellText(node, 4));
            var objectAvailability = rawObject switch
            {
                null => "absent",
                "--" or "N/A" => "unavailable",
                _ => "available",
            };
            facts.Add(new(
                new(
                    RequiredInt32(node, "ordinal"),
                    RequiredInt32Array(node, "path"),
                    start,
                    end,
                    name),
                depth,
                childCount,
                EventKind(rawDescription, depth, childCount, start, end),
                objectAvailability == "available" ? rawObject : null,
                objectAvailability));
        }

        var returned = RequiredInt32(export, "returnedCount");
        if (returned != facts.Count)
        {
            throw new CaptureViewerSchemaException(
                "The capture event returned count does not match its node page.");
        }
        var total = RequiredInt32(export, "totalCount");
        if (RequiredInt32(export, "visitedCount") != total)
        {
            throw new CaptureViewerSchemaException(
                "The capture event tree did not close against its full preorder traversal.");
        }
        var hasMore = RequiredBoolean(export, "hasMore");
        if (RequiredBoolean(export, "truncated") != hasMore)
        {
            throw new CaptureViewerSchemaException(
                "The capture event continuation flags disagree.");
        }
        int? next = hasMore ? checked(requestedCursor + returned) : null;
        return new(new(
            facts,
            requestedCursor,
            requestedLimit,
            total,
            returned,
            hasMore,
            next));
    }

    public static CaptureEventParametersValue ProjectParameters(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        var export = RequiredObject(root, "parameters");
        RequireColumns(export, [0, 1, 2]);
        RequireHeaders(export, (0, "Name"), (1, "Value"), (2, "Type"));
        ValidateCompleteModel(export);
        if (RequiredInt32(export, "maxDepth") != 64 ||
            RequiredBoolean(export, "includeItemData") ||
            RequiredInt32(export, "limit") != 1000)
        {
            throw new CaptureViewerSchemaException(
                "The capture parameters were not exported through the pinned bounded projection.");
        }

        var nodes = RequiredArray(export, "nodes");
        var namesByPath = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in nodes.EnumerateArray())
        {
            namesByPath[PathKey(RequiredInt32Array(node, "path"))] =
                CellText(node, 0) ?? string.Empty;
        }

        var facts = new List<CaptureEventParameterFact>(nodes.GetArrayLength());
        foreach (var node in nodes.EnumerateArray())
        {
            var numericPath = RequiredInt32Array(node, "path");
            var semanticPath = new List<string>(numericPath.Count);
            for (var length = 1; length <= numericPath.Count; length++)
            {
                if (!namesByPath.TryGetValue(
                        PathKey(numericPath.Take(length)), out var segment) ||
                    string.IsNullOrWhiteSpace(segment))
                {
                    throw new CaptureViewerSchemaException(
                        "A capture parameter path has an unnamed segment.");
                }
                semanticPath.Add(segment);
            }
            var name = CellText(node, 0) ?? string.Empty;
            var value = CellValue(node, 1, "display");
            facts.Add(new(
                semanticPath,
                name,
                ToSafeValue(value),
                SafeValueKind(value),
                EmptyToNull(CellText(node, 2)),
                RequiredInt32(node, "depth")));
        }
        return new(scope, scope.Name, facts);
    }

    public static CaptureEventTablesValue ProjectEventFacts(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        string requestedFamily,
        int cursor,
        int limit)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        if (RequiredString(root, "factFamily") != requestedFamily)
        {
            throw new CaptureViewerSchemaException(
                "The capture event fact family differs from the request.");
        }
        ValidateFactModelCounts(root, requestedFamily);

        var tables = new List<CaptureEventFactTable>();
        var rows = new List<CaptureEventStructuredRowFact>();
        var tableSourceOrdinal = 0;
        var rowSourceOrdinal = 0;
        foreach (var tableElement in RequiredArray(root, "tables").EnumerateArray())
        {
            var semantic = RequiredString(tableElement, "semantic");
            var context = RequiredString(tableElement, "context");
            var export = RequiredObject(tableElement, "export");
            ValidateCompleteModel(export);
            if (RequiredInt32(export, "limit") != 5000 ||
                RequiredInt32(export, "maxDepth") != 64 ||
                RequiredBoolean(export, "includeItemData"))
            {
                throw new CaptureViewerSchemaException(
                    "A capture fact table did not use the pinned bounded projection.");
            }
            var headerNames = new Dictionary<int, string>();
            var headerOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            var columns = new List<CaptureEventTableColumnFact>();
            foreach (var header in RequiredArray(export, "headers").EnumerateArray())
            {
                var column = RequiredInt32(header, "column");
                var rawName = ElementText(RequiredProperty(header, "display")) ?? string.Empty;
                var name = NormalizeHeader(semantic, column, rawName);
                var occurrence = headerOccurrences.GetValueOrDefault(name);
                headerOccurrences[name] = occurrence + 1;
                headerNames.Add(column, name);
                columns.Add(new(column, name, occurrence));
            }
            var tableOrdinal = tableSourceOrdinal++;
            var rawNodes = RequiredArray(export, "nodes");
            tables.Add(new(
                tableOrdinal,
                semantic,
                context,
                rawNodes.GetArrayLength(),
                columns));
            var rowOrdinal = 0;
            foreach (var node in rawNodes.EnumerateArray())
            {
                var fields = new List<CaptureEventFieldFact>();
                foreach (var cell in RequiredArray(node, "cells").EnumerateArray())
                {
                    var column = RequiredInt32(cell, "column");
                    if (!headerNames.TryGetValue(column, out var name))
                    {
                        throw new CaptureViewerSchemaException(
                            "A capture fact cell has no declared header.");
                    }
                    var valueElement = cell.TryGetProperty("display", out var display)
                        ? display
                        : default;
                    var value = ToSafeValue(valueElement);
                    fields.Add(new(
                        column,
                        name,
                        columns.Single(item => item.ColumnIndex == column).NameOccurrence,
                        value,
                        SafeValueKind(valueElement),
                        Availability(value)));
                }
                rows.Add(new(
                    rowSourceOrdinal++,
                    tableOrdinal,
                    semantic,
                    context,
                    rowOrdinal++,
                    RequiredInt32Array(node, "path"),
                    RequiredInt32(node, "depth"),
                    fields));
            }
        }
        if (tables.Count == 0)
        {
            throw new CaptureViewerSchemaException(
                "The capture event fact family returned no semantic tables.");
        }

        var pageItems = cursor >= rows.Count
            ? []
            : rows.Skip(cursor).Take(limit).ToArray();
        int? next = cursor + pageItems.Length < rows.Count
            ? cursor + pageItems.Length
            : null;
        return new(
            scope,
            requestedFamily,
            FamilyAvailability(requestedFamily),
            tables,
            new(pageItems, cursor, limit, rows.Count, pageItems.Length,
                next is not null, next));
    }

    public static CaptureObjectDetailsValue ProjectObjectDetails(
        JsonElement root,
        CaptureObjectFact expectedObject,
        int cursor,
        int limit)
    {
        var identity = RequiredObject(root, "objectIdentity");
        if (RequiredInt32(identity, "sourceOrdinal") != expectedObject.SourceOrdinal ||
            RequiredInt64(identity, "uid") != expectedObject.Uid ||
            RequiredInt32(identity, "uidOccurrence") != expectedObject.UidOccurrence ||
            RequiredString(identity, "name") != expectedObject.ObjectName ||
            RequiredString(identity, "type") != expectedObject.TypeName)
        {
            throw new CaptureViewerSchemaException(
                "The selected capture object identity differs from the metadata key.");
        }
        if (!RequiredBoolean(root, "selectionMatchesTarget"))
        {
            throw new CaptureViewerSchemaException(
                "The final Object Browser selection does not match the requested object.");
        }
        var target = RequiredObject(root, "targetSelection");
        var current = RequiredObject(root, "currentSelection");
        if (target.GetRawText() != current.GetRawText())
        {
            throw new CaptureViewerSchemaException(
                "The Object Browser selection changed before extraction.");
        }

        var propertiesExport = RequiredObject(root, "properties");
        RequireColumns(propertiesExport, [0, 1]);
        RequireHeaders(propertiesExport, (0, "Name"), (1, "Value"));
        ValidateCompleteModel(propertiesExport);
        if (RequiredInt32(propertiesExport, "limit") != 5000 ||
            RequiredInt32(propertiesExport, "maxDepth") != 64 ||
            RequiredBoolean(propertiesExport, "includeItemData"))
        {
            throw new CaptureViewerSchemaException(
                "The object properties did not use the pinned bounded projection.");
        }
        var propertyNodes = RequiredArray(propertiesExport, "nodes");
        var namesByPath = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in propertyNodes.EnumerateArray())
        {
            namesByPath[PathKey(RequiredInt32Array(node, "path"))] =
                CellText(node, 0) ?? string.Empty;
        }
        var properties = new List<CaptureObjectPropertyFact>(
            propertyNodes.GetArrayLength());
        foreach (var node in propertyNodes.EnumerateArray())
        {
            var numericPath = RequiredInt32Array(node, "path");
            var semanticPath = new List<string>();
            for (var length = 1; length <= numericPath.Count; ++length)
            {
                if (!namesByPath.TryGetValue(
                        PathKey(numericPath.Take(length)), out var segment))
                {
                    throw new CaptureViewerSchemaException(
                        "An object property path has no semantic segment.");
                }
                semanticPath.Add(segment);
            }
            var valueElement = CellValue(node, 1, "display");
            var value = ToSafeValue(valueElement);
            properties.Add(new(
                RequiredInt32(node, "ordinal"),
                semanticPath,
                CellText(node, 0) ?? string.Empty,
                value,
                SafeValueKind(valueElement),
                Availability(value),
                RequiredInt32(node, "depth")));
        }

        var usageExport = RequiredObject(root, "usages");
        RequireColumns(usageExport, [0, 1, 2]);
        ValidateCompleteModel(usageExport);
        if (RequiredInt32(usageExport, "totalCount") == 0)
        {
            if (RequiredInt32(usageExport, "rootColumns") != 3 ||
                RequiredArray(usageExport, "headers").GetArrayLength() != 0)
            {
                throw new CaptureViewerSchemaException(
                    "The empty object usage model has an unexpected shape.");
            }
        }
        else
        {
            RequireHeaders(usageExport,
                (0, "Event"), (1, "Usage"), (2, "Description"));
        }
        var usages = new List<CaptureObjectUsageFact>();
        var usageSourceOrdinal = 0;
        foreach (var node in RequiredArray(usageExport, "nodes").EnumerateArray())
        {
            var eventText = CellText(node, 0);
            if (!int.TryParse(eventText, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var eventIndex) || eventIndex < 0)
            {
                throw new CaptureViewerSchemaException(
                    "An object usage row has an invalid event index.");
            }
            usages.Add(new(
                usageSourceOrdinal++,
                eventIndex,
                CellFlatText(node, 1) ?? string.Empty,
                CellFlatText(node, 2) ?? string.Empty));
        }
        var pageItems = cursor >= usages.Count
            ? []
            : usages.Skip(cursor).Take(limit).ToArray();
        int? next = cursor + pageItems.Length < usages.Count
            ? cursor + pageItems.Length
            : null;
        return new(
            expectedObject,
            properties,
            new(pageItems, cursor, limit, usages.Count, pageItems.Length,
                next is not null, next),
            "unavailable");
    }

    public static CaptureLiveTargetExportValue ProjectLiveTargetExport(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        int targetOrdinal)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        if (!RequiredBoolean(root, "finalSelectionMatchesTarget") ||
            !RequiredBoolean(root, "liveReplayStopped") ||
            !RequiredBoolean(root, "exportComplete") ||
            !RequiredBoolean(root, "exportActionTriggered") ||
            RequiredInt32(root, "exportActionCount") != 1 ||
            RequiredInt32(root, "currentTargetOpenRow") != targetOrdinal)
        {
            throw new CaptureViewerSchemaException(
                "The Live Replay target export lifecycle differs from the pinned projection.");
        }
        var targetName = RequiredString(root, "currentTargetName");
        var path = RequiredString(root, "exportPath");
        var reportedLength = RequiredInt64(root, "exportByteLength");
        if (string.IsNullOrWhiteSpace(targetName) || !Path.IsPathFullyQualified(path) ||
            !File.Exists(path))
        {
            throw new CaptureViewerSchemaException(
                "The Live Replay target export has no exact retained artifact.");
        }

        try
        {
            using var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read,
                1024 * 1024, FileOptions.SequentialScan);
            if (stream.Length != reportedLength || stream.Length < 24)
            {
                throw new CaptureViewerSchemaException(
                    "The retained target export length differs from the Viewer proof.");
            }
            Span<byte> header = stackalloc byte[24];
            if (stream.Read(header) != header.Length ||
                !header[..8].SequenceEqual(new byte[]
                    { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            {
                throw new CaptureViewerSchemaException(
                    "The retained target export is not PNG data.");
            }
            var width = BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
            var height = BinaryPrimitives.ReadInt32BigEndian(header[20..24]);
            if (width is <= 0 or > 65_535 || height is <= 0 or > 65_535)
            {
                throw new CaptureViewerSchemaException(
                    "The retained target export has invalid PNG dimensions.");
            }
            stream.Position = 0;
            var sha256 = Convert.ToHexString(SHA256.HashData(stream));
            return new(
                scope,
                targetOrdinal,
                targetName,
                new(path, "png", "image/png", stream.Length, sha256,
                    width, height, true),
                "startedSampledStopped");
        }
        catch (CaptureViewerSchemaException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new CaptureViewerSchemaException(
                $"The retained target export could not be validated: {exception.GetType().Name}.");
        }
    }

    public static CaptureLiveTargetPixelValue ProjectLiveTargetPixel(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath,
        int targetOrdinal,
        int requestedX,
        int requestedY)
    {
        var scope = ProjectVerifiedScope(root, requestedOrdinal, requestedPath);
        if (!RequiredBoolean(root, "finalSelectionMatchesTarget") ||
            !RequiredBoolean(root, "liveReplayStopped") ||
            !RequiredBoolean(root, "pixelComplete") ||
            RequiredInt32(root, "currentTargetOpenRow") != targetOrdinal ||
            RequiredInt32(root, "pixelX") != requestedX ||
            RequiredInt32(root, "pixelY") != requestedY)
        {
            throw new CaptureViewerSchemaException(
                "The Live Replay pixel scope differs from the request.");
        }
        var width = RequiredInt32(root, "pixelWidth");
        var height = RequiredInt32(root, "pixelHeight");
        if (width <= 0 || height <= 0 || requestedX >= width || requestedY >= height)
        {
            throw new CaptureViewerSchemaException(
                "The Live Replay pixel dimensions are invalid.");
        }
        var pixel = RequiredObject(root, "pixel");
        var values = RequiredObject(pixel, "values");
        RequireColumns(values, [0, 1]);
        RequireHeaders(values, (0, "Color"), (1, "Post Processed Color"));
        ValidateCompleteModel(values);
        if (RequiredInt32(values, "limit") != 100 ||
            RequiredInt32(values, "maxDepth") != 2 ||
            RequiredBoolean(values, "includeItemData"))
        {
            throw new CaptureViewerSchemaException(
                "The pixel values did not use the pinned bounded projection.");
        }
        var channels = RequiredArray(pixel, "channels");
        var nodes = RequiredArray(values, "nodes");
        if (channels.GetArrayLength() == 0 ||
            channels.GetArrayLength() != nodes.GetArrayLength())
        {
            throw new CaptureViewerSchemaException(
                "The pixel channel labels do not match the value rows.");
        }
        var facts = new List<CaptureLivePixelChannelFact>(channels.GetArrayLength());
        var names = new HashSet<string>(StringComparer.Ordinal);
        var channelEnumerator = channels.EnumerateArray();
        var nodeEnumerator = nodes.EnumerateArray();
        var sourceOrdinal = 0;
        while (channelEnumerator.MoveNext() && nodeEnumerator.MoveNext())
        {
            var channel = ElementText(channelEnumerator.Current);
            if (string.IsNullOrWhiteSpace(channel) || !names.Add(channel))
            {
                throw new CaptureViewerSchemaException(
                    "A pixel channel label is empty or duplicated.");
            }
            var rawText = CellText(nodeEnumerator.Current, 0);
            var processedText = CellText(nodeEnumerator.Current, 1);
            var raw = ParsePixelNumber(rawText);
            var processed = ParsePixelNumber(processedText);
            facts.Add(new(
                sourceOrdinal++,
                channel,
                raw.Value,
                rawText,
                raw.Availability,
                processed.Value,
                processedText,
                processed.Availability));
        }
        return new(
            scope,
            targetOrdinal,
            RequiredString(root, "currentTargetName"),
            requestedX,
            requestedY,
            width,
            height,
            facts,
            "unavailable",
            "startedSampledStopped");
    }

    private static (decimal? Value, string Availability) ParsePixelNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (null, "absent");
        if (text is "--" or "N/A") return (null, "unavailable");
        if (!decimal.TryParse(text, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var value))
        {
            throw new CaptureViewerSchemaException(
                "A decoded pixel value is not a finite invariant number.");
        }
        return (value, "available");
    }

    private static CaptureEventKey ProjectVerifiedScope(
        JsonElement root,
        int? requestedOrdinal,
        string? requestedPath)
    {
        if (!RequiredBoolean(root, "selectionMatchesTarget"))
        {
            throw new CaptureViewerSchemaException(
                "The final capture event selection does not match the requested event.");
        }
        var target = RequiredObject(root, "targetSelection");
        var current = RequiredObject(root, "currentSelection");
        if (target.GetRawText() != current.GetRawText())
        {
            throw new CaptureViewerSchemaException(
                "The final capture event selection changed before parameter extraction.");
        }
        var scope = ProjectSelection(target);
        if (requestedOrdinal is not null)
        {
            if (scope.PreorderOrdinal != requestedOrdinal.Value ||
                RequiredString(RequiredObject(root, "eventSelector"), "kind") != "ordinal")
            {
                throw new CaptureViewerSchemaException(
                    "The selected capture event ordinal differs from the request.");
            }
        }
        else
        {
            var requested = requestedPath!.Split('.')
                .Select(part => int.Parse(part, CultureInfo.InvariantCulture))
                .ToArray();
            if (!scope.TreePath.SequenceEqual(requested) ||
                RequiredString(RequiredObject(root, "eventSelector"), "kind") != "path")
            {
                throw new CaptureViewerSchemaException(
                    "The selected capture event path differs from the request.");
            }
        }

        return scope;
    }

    private static void ValidateFactModelCounts(
        JsonElement root,
        string family)
    {
        var counts = RequiredObject(root, "modelCounts");
        (string Name, int Count)[] expected = family switch
        {
            "state" =>
            [
                ("rasterizer", 1), ("depth", 1), ("multisample", 1),
                ("stencilOps", 1), ("attachmentBlend", 1),
                ("vertexAttributes", 1), ("vertexBuffers", 1),
                ("indexBuffer", 1), ("viewports", 1),
                ("rectangleModels", 3), ("populatedRectangleModels", 1),
                ("inputAssemblerModels", 1), ("blendConstantsModels", 1),
                ("stencilStateModels", 1),
            ],
            "bindings" =>
            [
                ("bufferStageModels", 13),
                ("imageStageModels", 13),
                ("samplerStageModels", 13),
            ],
            "shaders" => [("shaderStageModels", 13)],
            "targets" => [("target", 1)],
            "resources" =>
            [
                ("bufferStageModels", 13),
                ("imageStageModels", 13),
                ("samplerStageModels", 13),
                ("target", 1),
            ],
            _ => throw new CaptureViewerSchemaException(
                $"Unknown capture fact family '{family}'."),
        };
        foreach (var item in expected)
        {
            if (RequiredInt32(counts, item.Name) != item.Count)
            {
                throw new CaptureViewerSchemaException(
                    $"Capture fact family '{family}' model count '{item.Name}' changed.");
            }
        }
    }

    private static IReadOnlyList<CaptureFactAvailability> FamilyAvailability(
        string family) => family switch
        {
            "state" => [new("apiState", "available")],
            "bindings" => [new("bindings", "available")],
            "shaders" =>
            [
                new("inventory", "available"),
                new("source", "unavailable"),
                new("bytecode", "unavailable"),
                new("usage", "unavailable"),
            ],
            "targets" =>
            [
                new("metadata", "available"),
                new("contents", "unavailable"),
            ],
            "resources" =>
            [
                new("descriptions", "available"),
                new("memoryPlacement", "unavailable"),
                new("aliasing", "unavailable"),
                new("contents", "unavailable"),
            ],
            _ => throw new CaptureViewerSchemaException(
                $"Unknown capture fact family '{family}'."),
        };

    private static string Availability(object? value)
    {
        if (value is null) return "absent";
        if (value is string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "absent";
            if (text is "--" or "N/A") return "unavailable";
        }
        return "available";
    }

    private static string NormalizeHeader(
        string semantic,
        int column,
        string rawName)
    {
        if ((semantic is "inputAssembler" or "blendConstants" or
                "stencilState" or "shader") &&
            rawName == (column + 1).ToString(CultureInfo.InvariantCulture))
        {
            return column == 0 ? "Property" : "Value";
        }
        return rawName;
    }

    private static CaptureEventKey ProjectSelection(JsonElement summary)
    {
        if (!RequiredBoolean(summary, "valid"))
        {
            throw new CaptureViewerSchemaException(
                "The capture event selection is invalid.");
        }
        var cells = RequiredArray(summary, "cells");
        if (cells.GetArrayLength() < 5)
        {
            throw new CaptureViewerSchemaException(
                "The capture event selection lacks its semantic columns.");
        }
        var rawDescription = ElementText(cells[0]) ?? string.Empty;
        var (start, end) = ParseEventSpan(cells[1]);
        var ordinal = RequiredInt32(summary, "preorderOrdinal");
        if (ordinal < 0)
        {
            throw new CaptureViewerSchemaException(
                "The capture event selection has no preorder identity.");
        }
        return new(
            ordinal,
            RequiredInt32Array(summary, "path"),
            start,
            end,
            EventName(rawDescription));
    }

    private static (int Start, int End) ParseEventSpan(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var single) &&
            single >= 0)
        {
            return (single, single);
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            var match = EventRangePattern.Match(value.GetString() ?? string.Empty);
            if (match.Success &&
                int.TryParse(match.Groups["start"].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var start) &&
                int.TryParse(match.Groups["end"].Value, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var end) &&
                start >= 0 && end >= start)
            {
                return (start, end);
            }
        }
        throw new CaptureViewerSchemaException(
            "A capture event has an invalid event index or range.");
    }

    private static string EventName(string description)
    {
        var trimmed = description.Trim();
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return trimmed[2..].TrimStart();
        }
        var opening = trimmed.IndexOf('(');
        return opening > 0 ? trimmed[..opening].TrimEnd() : trimmed;
    }

    private static string EventKind(
        string description,
        int depth,
        int childCount,
        int start,
        int end)
    {
        var trimmed = description.TrimStart();
        if (depth == 0 && trimmed.StartsWith("Frame ", StringComparison.Ordinal))
        {
            return "frame";
        }
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return "annotation";
        }
        if (trimmed.Contains('('))
        {
            return "apiCall";
        }
        if (childCount > 0)
        {
            return "marker";
        }
        return start != end ? "range" : "event";
    }

    private static void ValidateCompleteModel(JsonElement export)
    {
        if (!RequiredBoolean(export, "totalCountExact") ||
            RequiredBoolean(export, "truncated") ||
            RequiredInt32(export, "returnedCount") != RequiredInt32(export, "totalCount"))
        {
            throw new CaptureViewerSchemaException(
                "The capture event parameter tree is incomplete.");
        }
    }

    private static void RequireColumns(JsonElement export, IReadOnlyList<int> expected)
    {
        var columns = RequiredArray(export, "selectedColumns")
            .EnumerateArray().Select(value => value.GetInt32()).ToArray();
        if (!columns.SequenceEqual(expected))
        {
            throw new CaptureViewerSchemaException(
                "The capture Viewer column projection changed.");
        }
    }

    private static void RequireHeaders(
        JsonElement export,
        params (int Column, string Name)[] expected)
    {
        var headers = RequiredArray(export, "headers").EnumerateArray()
            .ToDictionary(
                header => RequiredInt32(header, "column"),
                header => RequiredString(header, "display"));
        if (headers.Count != expected.Length ||
            expected.Any(item => !headers.TryGetValue(item.Column, out var name) ||
                name != item.Name))
        {
            throw new CaptureViewerSchemaException(
                "The capture Viewer semantic headers changed.");
        }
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
                return cell.TryGetProperty(property, out var value) ? value : default;
            }
        }
        return default;
    }

    private static string? CellText(JsonElement node, int column) =>
        ElementText(CellValue(node, column, "display"));

    private static string? CellFlatText(JsonElement node, int column)
    {
        var value = CellValue(node, column, "display");
        return value.ValueKind == JsonValueKind.Array
            ? string.Join(", ", value.EnumerateArray().Select(ElementText))
            : ElementText(value);
    }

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
            JsonValueKind.Number when element.TryGetUInt64(out var unsigned) => unsigned,
            JsonValueKind.Number when element.TryGetDecimal(out var number) => number,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.Array => element.EnumerateArray().Select(ToSafeValue).ToArray(),
            _ => element.ToString(),
        };

    private static string SafeValueKind(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Undefined => "absent",
            JsonValueKind.Null => "null",
            JsonValueKind.String => "string",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Number when element.TryGetInt64(out _) ||
                element.TryGetUInt64(out _) => "integer",
            JsonValueKind.Number => "number",
            JsonValueKind.Array => "list",
            _ => "opaque",
        };

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string PathKey(IEnumerable<int> path) => string.Join('.', path);

    private static JsonElement RequiredObject(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Object)
        {
            throw new CaptureViewerSchemaException($"Missing object '{name}'.");
        }
        return value;
    }

    private static JsonElement RequiredProperty(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value))
        {
            throw new CaptureViewerSchemaException($"Missing property '{name}'.");
        }
        return value;
    }

    private static JsonElement RequiredArray(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Array)
        {
            throw new CaptureViewerSchemaException($"Missing array '{name}'.");
        }
        return value;
    }

    private static string RequiredString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            throw new CaptureViewerSchemaException($"Missing string '{name}'.");
        }
        return value.GetString()!;
    }

    private static int RequiredInt32(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || !value.TryGetInt32(out var result))
        {
            throw new CaptureViewerSchemaException($"Missing integer '{name}'.");
        }
        return result;
    }

    private static long RequiredInt64(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || !value.TryGetInt64(out var result))
        {
            throw new CaptureViewerSchemaException($"Missing integer '{name}'.");
        }
        return result;
    }

    private static bool RequiredBoolean(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) ||
            value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new CaptureViewerSchemaException($"Missing boolean '{name}'.");
        }
        return value.GetBoolean();
    }

    private static IReadOnlyList<int> RequiredInt32Array(JsonElement parent, string name)
    {
        var values = RequiredArray(parent, name);
        var result = new List<int>(values.GetArrayLength());
        foreach (var value in values.EnumerateArray())
        {
            if (!value.TryGetInt32(out var item) || item < 0)
            {
                throw new CaptureViewerSchemaException(
                    $"Array '{name}' contains an invalid row index.");
            }
            result.Add(item);
        }
        return result;
    }
}
