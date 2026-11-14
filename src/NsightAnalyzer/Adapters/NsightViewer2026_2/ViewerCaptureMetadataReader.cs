using NsightAnalyzer.Core;
using System.Text.Json;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static class ViewerCaptureMetadataReader
{
    private const string Schema = "NsightSolidProbeTraceMetadataV1";

    public static async Task<OperationResult> ReadAsync(
        string tracePath, string? viewerPath, int timeoutMs, int cursor, int limit)
    {
        var opened = await TraceArtifactReader.OpenAsync(tracePath, "localWeak", timeoutMs);
        if (!opened.IsSuccess) return OperationResult.Failure(opened.Error!);
        var artifact = opened.Artifact!;
        var probe = await ViewerProbeRunner.RunAsync(artifact, ViewerProbeMode.TraceMetadata,
            Schema, new Dictionary<string, string>(), viewerPath, timeoutMs);
        if (!probe.IsSuccess) return OperationResult.Failure(probe.Error!);
        using var run = probe.Run!;
        try
        {
            var root = run.Document.RootElement;
            Require(root.GetProperty("metadataScope").GetString() == "trace" &&
                root.GetProperty("metadataViewCount").GetInt32() == 1 &&
                root.GetProperty("metadataStable").GetBoolean() &&
                root.GetProperty("stableMetadataSamples").GetInt32() >= 3,
                "Capture metadata did not establish one stable whole-trace source.");
            var fields = ProjectExport(root.GetProperty("metadata"), cursor, limit);
            return OperationResult.Success(new CaptureMetadataValue(artifact.ToContract(), "wholeTrace", fields),
                [ViewerProbeRunner.CreateProvenance(run, artifact, "trace.metadata/v1")],
                ViewerFactSupport.ViewerWarnings);
        }
        catch (Exception exception) when (exception is BridgeSchemaException or
            KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        {
            return ViewerFactSupport.ProjectionFailure(exception);
        }
    }

    internal static Page<CaptureMetadataField> ProjectExport(JsonElement export, int cursor, int limit)
    {
        if (cursor < 0 || limit < 1) throw new ArgumentOutOfRangeException(nameof(cursor));
        var nodes = export.GetProperty("nodes");
        Require(nodes.ValueKind == JsonValueKind.Array, "Capture metadata nodes must be an array.");
        var count = nodes.GetArrayLength();
        Require(count is > 0 and <= 512 && export.GetProperty("totalCountExact").GetBoolean() &&
            !export.GetProperty("truncated").GetBoolean() && !export.GetProperty("hasMore").GetBoolean() &&
            export.GetProperty("offset").GetInt32() == 0 &&
            export.GetProperty("totalCount").GetInt32() == count &&
            export.GetProperty("returnedCount").GetInt32() == count &&
            export.GetProperty("visitedCount").GetInt32() == count &&
            export.GetProperty("rootColumns").GetInt32() == 2 &&
            export.GetProperty("selectedColumns").EnumerateArray().Select(c => c.GetInt32())
                .SequenceEqual([0, 1]), "Capture metadata export is incomplete or has unexpected columns.");

        var fields = new List<CaptureMetadataField>();
        var paths = new Dictionary<string, IReadOnlyList<CaptureMetadataSection>>(StringComparer.Ordinal);
        var expectedChildren = new Dictionary<string, int>(StringComparer.Ordinal);
        var actualChildren = new Dictionary<string, int>(StringComparer.Ordinal);
        var occurrences = new Dictionary<(string Parent, string Name), int>();
        var previousPath = Array.Empty<int>();
        var ordinal = 0;
        foreach (var node in nodes.EnumerateArray())
        {
            var path = node.GetProperty("path").EnumerateArray().Select(p => p.GetInt32()).ToArray();
            var childCount = node.GetProperty("childCount").GetInt32();
            Require(node.GetProperty("ordinal").GetInt32() == ordinal &&
                path.Length is > 0 and <= 9 && path.All(p => p >= 0) &&
                node.GetProperty("depth").GetInt32() == path.Length - 1 &&
                node.GetProperty("row").GetInt32() == path[^1] && childCount >= 0,
                "Capture metadata row identity is invalid.");
            var parent = string.Join('/', path[..^1]);
            var key = string.Join('/', path);
            Require(!paths.ContainsKey(key), "Capture metadata repeats a source row.");
            Require(path.Length == 1 || paths.ContainsKey(parent), "Capture metadata has an orphan field.");
            // A complete preorder must visit every sibling in source order.
            var siblingOrdinal = actualChildren.GetValueOrDefault(parent);
            Require(path[^1] == siblingOrdinal &&
                (ordinal == 0 || path.Length <= previousPath.Length + 1) &&
                (ordinal == 0 || Follows(previousPath, path)) &&
                (path.Length <= previousPath.Length ||
                    path[..^1].SequenceEqual(previousPath)), "Capture metadata source order is invalid.");
            actualChildren[parent] = siblingOrdinal + 1;
            expectedChildren[key] = childCount;
            var cells = node.GetProperty("cells").EnumerateArray().ToArray();
            Require(cells.Length == 2 && cells.Select(c => c.GetProperty("column").GetInt32())
                .Order().SequenceEqual([0, 1]), "Capture metadata cells are missing or duplicated.");
            var name = Cell(cells, 0);
            var value = Cell(cells, 1);
            Require(!string.IsNullOrWhiteSpace(name) && name.Length <= 1024 &&
                (value is null || value.Length <= 16_384), "Capture metadata field text is invalid or oversized.");
            var occurrenceKey = (parent, name!);
            var occurrence = occurrences.GetValueOrDefault(occurrenceKey);
            occurrences[occurrenceKey] = occurrence + 1;
            IReadOnlyList<CaptureMetadataSection> sectionPath = path.Length == 1 ? [] : paths[parent];
            paths[key] = [.. sectionPath, new(name!, occurrence)];
            if (childCount == 0 || value is not null)
                fields.Add(new(sectionPath, name!, occurrence, ordinal, value,
                    value is null ? "absent" : value.Length == 0 ? "empty" : "available"));
            previousPath = path;
            ordinal++;
        }
        Require(actualChildren.GetValueOrDefault("") == export.GetProperty("rootRows").GetInt32() &&
            expectedChildren.All(pair => actualChildren.GetValueOrDefault(pair.Key) == pair.Value),
            "Capture metadata hierarchy is incomplete.");
        var page = fields.Skip(cursor).Take(limit).ToArray();
        int? nextCursor = (long)cursor + page.Length < fields.Count ? cursor + page.Length : null;
        return new(page, cursor, limit, fields.Count, page.Length, nextCursor is not null, nextCursor);
    }

    private static string? Cell(JsonElement[] cells, int column)
    {
        var value = cells.Single(c => c.GetProperty("column").GetInt32() == column).GetProperty("display");
        Require(value.ValueKind is JsonValueKind.String or JsonValueKind.Null,
            "Capture metadata contains a non-text value.");
        return value.ValueKind == JsonValueKind.Null ? null : value.GetString();
    }

    private static bool Follows(int[] previous, int[] next)
    {
        for (var index = 0; index < Math.Min(previous.Length, next.Length); index++)
            if (previous[index] != next[index]) return previous[index] < next[index];
        return previous.Length < next.Length;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new BridgeSchemaException(message);
    }
}
