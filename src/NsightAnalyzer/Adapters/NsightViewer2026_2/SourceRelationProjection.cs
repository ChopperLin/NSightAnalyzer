using System.Text.Json;
using System.Text.RegularExpressions;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal static partial class BridgeProjection
{
    internal static SourceInstructionRelationsValue ProjectSourceRelations(
        JsonElement root, int? eventOrdinal, string? eventPath, ShaderSourceSelection selection,
        int line, int cursor, int limit)
    {
        var scope = VerifyShaderSourceSelection(root, eventOrdinal, eventPath, selection);
        foreach (var proof in new[] { "sourceLineProviderMatches", "sourceLineSelectionMatches",
                     "sourceLineInstructionPanelMatches", "sourceLineAllLocationsRequested", "sourceLineSummaryMatches" })
            if (!RequiredBoolean(root, proof)) throw new BridgeSchemaException("The requested source-line context was not established.");
        if (RequiredInt32(root, "sourceLineRequested") != line || RequiredString(root, "sourceLineViewKind") != "dxil" ||
            RequiredInt32(root, "sourceLineMatchCount") != 1 ||
            !RequiredString(root, "sourceLineProviderLabel").Equals($"dxil ({selection.Shader.Hash![2..]})", StringComparison.OrdinalIgnoreCase))
            throw new BridgeSchemaException("The decoded source-line identity differs from the request.");

        var rows = new List<SourceInstructionRelationFact>();
        var self = ReadRelationTable(root, "self", "SelfInstructionMix", rows);
        var inputs = ReadRelationTable(root, "inputDependency", "InputDependencies", rows);
        var outputs = ReadRelationTable(root, "outputStallLocation", "OutputStallLocations", rows);
        if (!root.TryGetProperty("sourceLineSamples", out var samples) ||
            !root.TryGetProperty("sourceLineInstructionVector", out var instructions) ||
            self.SampleCount != RequiredSampleCount(samples, "selected source-line samples") ||
            self.InstructionCount != RequiredSampleCount(instructions, "selected source-line instructions") ||
            self.InstructionCount <= 0)
            throw new BridgeSchemaException("Source-line instruction tables do not close to the selected source row.");

        static int KindOrder(string kind) => kind == "self" ? 0 : kind == "inputDependency" ? 1 : 2;
        var ordered = rows.OrderBy(row => KindOrder(row.Kind))
            .ThenBy(row => row.Category.Pipe, StringComparer.Ordinal)
            .ThenBy(row => row.Category.Family, StringComparer.Ordinal)
            .ThenBy(row => row.Category.Operation, StringComparer.Ordinal)
            .ThenBy(row => row.Category.Occurrence)
            .ThenBy(row => row.RowKind == "category" ? 0 : 1)
            .ThenBy(row => row.Location, StringComparer.Ordinal)
            .ThenBy(row => row.SourceOrdinal).ToArray();
        var page = ordered.Skip(cursor).Take(limit).ToArray();
        int? next = cursor + page.Length < ordered.Length ? cursor + page.Length : null;
        return new(scope, selection.Shader, "dxil", line, self, inputs, outputs, "allRequested",
            new(page, cursor, limit, ordered.Length, page.Length, next is not null, next));
    }

    private static SourceRelationSummary ReadRelationTable(JsonElement root, string kind, string prefix,
        List<SourceInstructionRelationFact> destination)
    {
        var table = RelationView(root, prefix + "Table", "QSortFilterProxyModel");
        var summary = RelationView(root, prefix + "Summary", "QIdentityProxyModel");
        ValidateCompleteModel(table, "Source instruction relation table");
        ValidateCompleteModel(summary, "Source instruction relation summary");
        var totalNodes = RequiredArray(summary, "nodes");
        if (totalNodes.GetArrayLength() != 1) throw new BridgeSchemaException("The instruction summary has an unexpected shape.");
        var totalSamples = RequiredSampleCount(CellValue(totalNodes[0], 1, "display"), "instruction summary samples");
        var totalInstructions = RequiredSampleCount(CellValue(totalNodes[0], 2, "display"), "instruction summary instructions");
        var nodes = RequiredArray(table, "nodes").EnumerateArray().ToArray();
        if (nodes.Length > 0)
        {
            var headers = HeadersByColumn(table);
            var expected = new[] { "Pipe", "Family", "Operation", kind == "self" ? "Samples" : "Dependency-Attributed Samples", "Instructions" };
            for (var column = 0; column < expected.Length; column++)
                if (!headers.TryGetValue(column, out var header) || header != expected[column])
                    throw new BridgeSchemaException("The instruction relation columns changed.");
        }
        var occurrences = new Dictionary<(string, string, string?), int>();
        var categories = 0;
        var locations = 0;
        long categorySamples = 0, categoryInstructions = 0;
        for (var index = 0; index < nodes.Length;)
        {
            var categoryNode = nodes[index++];
            if (RequiredInt32(categoryNode, "depth") != 0) throw new BridgeSchemaException("A relation category is not a root row.");
            var pipe = CellText(categoryNode, 0);
            var family = CellText(categoryNode, 1);
            var operation = EmptyToNull(CellText(categoryNode, 2));
            if (string.IsNullOrWhiteSpace(pipe) || string.IsNullOrWhiteSpace(family))
                throw new BridgeSchemaException("An instruction category has no identity.");
            var key = (pipe, family, operation);
            var occurrence = occurrences.GetValueOrDefault(key);
            occurrences[key] = occurrence + 1;
            var category = new SourceRelationCategory(pipe, family, operation, occurrence);
            var fact = RelationRow(kind, "category", categoryNode, category, null);
            destination.Add(fact);
            categorySamples = checked(categorySamples + fact.SampleCount);
            categoryInstructions = checked(categoryInstructions + fact.InstructionCount);
            categories++;
            var children = RequiredInt32(categoryNode, "childCount");
            var parentPath = RequiredInt32Array(categoryNode, "path");
            for (var child = 0; child < children; child++)
            {
                if (index >= nodes.Length) throw new BridgeSchemaException("A relation category is truncated.");
                var node = nodes[index++];
                var path = RequiredInt32Array(node, "path");
                if (RequiredInt32(node, "depth") != 1 || RequiredInt32(node, "childCount") != 0 ||
                    path.Count != parentPath.Count + 1 || !path.Take(parentPath.Count).SequenceEqual(parentPath))
                    throw new BridgeSchemaException("A related source location has an unexpected hierarchy.");
                var label = CellText(node, 0);
                if (string.IsNullOrWhiteSpace(label)) throw new BridgeSchemaException("A related source location has no label.");
                destination.Add(RelationRow(kind, "location", node, category, label));
                locations++;
            }
        }
        if (categorySamples != totalSamples || categoryInstructions != totalInstructions)
            throw new BridgeSchemaException("Instruction categories do not close to their independent summary.");
        return new(nodes.Length == 0 ? "empty" : "available", categories, locations, totalSamples, totalInstructions);
    }

    private static SourceInstructionRelationFact RelationRow(string kind, string rowKind, JsonElement node,
        SourceRelationCategory category, string? location)
    {
        var samples = CellValue(node, 3, "display");
        var instructions = CellValue(node, 4, "display");
        string? hash = null;
        int? line = null;
        if (location is not null)
        {
            var match = Regex.Match(location, @"^dxil \((?<hash>[0-9a-fA-F]{16})\):(?<line>[0-9]+)$", RegexOptions.CultureInvariant);
            if (match.Success && int.TryParse(match.Groups["line"].Value, out var number))
            {
                hash = "0x" + match.Groups["hash"].Value.ToLowerInvariant();
                line = number;
            }
        }
        return new(kind, rowKind, RequiredInt32(node, "ordinal"), category, location, hash, line,
            kind == "self" ? "selfSamples" : "dependencyAttributedSamples",
            RequiredSampleCount(samples, "instruction relation samples"),
            RequiredSampleCount(instructions, "instruction relation count"),
            instructions.ValueKind == JsonValueKind.Array ? ParseInstructionMix(CellTooltipText(node, 4) ?? string.Empty) : null,
            samples.ValueKind == JsonValueKind.Array ? ProjectShaderStallBreakdown(samples) : null);
    }

    private static JsonElement RelationView(JsonElement root, string name, string modelClass)
    {
        var matches = RequiredArray(root, "models").EnumerateArray().Where(model =>
            RequiredString(model, "class") == modelClass && model.TryGetProperty("attachedViews", out var views) &&
            views.EnumerateArray().Any(view => view.TryGetProperty("viewObjectName", out var value) && value.GetString() == name)).ToArray();
        if (matches.Length != 1) throw new BridgeSchemaException("An instruction relation view is missing or ambiguous.");
        return RequiredObject(matches[0], "export");
    }
}
