using System.Globalization;
using System.Text.Json;
using NsightAnalyzer.Contracts;
using NsightAnalyzer.Core;

namespace NsightAnalyzer.Adapters.NsightCapture2026_2;

internal sealed class CaptureMetadataSchemaException : Exception
{
    public CaptureMetadataSchemaException(string message) : base(message) { }
}

internal static class CaptureMetadataProjection
{
    internal static CaptureInfoValue ProjectInfo(
        JsonElement root,
        CaptureArtifact artifact,
        CaptureReplayRun run)
    {
        var hasUnsupportedOperation = ProjectHasUnsupportedOperations(root);

        var graphicsApisObject = Property(root, "graphics_apis");
        Require(graphicsApisObject.ValueKind == JsonValueKind.Object,
            "graphics_apis is not an object.");
        RequireUniqueProperties(graphicsApisObject, "graphics_apis");
        var graphicsApis = graphicsApisObject.EnumerateObject()
            .Select(property => Bounded(property.Name, "graphics API", 128, allowEmpty: false))
            .ToArray();
        Require(graphicsApis.Length > 0, "Capture metadata has no graphics API.");

        var primaryApi = String(root, "primary_api", 128);
        Require(graphicsApis.Contains(primaryApi, StringComparer.Ordinal),
            "The primary API is absent from graphics_apis.");

        var capturedFrameText = String(root, "captured_frame", 32);
        Require(int.TryParse(capturedFrameText, NumberStyles.None,
                CultureInfo.InvariantCulture, out var capturedFrame) && capturedFrame >= 0,
            "captured_frame is not a non-negative integer string.");
        var nonPortableText = String(root, "non_portable", 16);
        Require(bool.TryParse(nonPortableText, out var nonPortable),
            "non_portable is not a boolean string.");

        var decoder = new CaptureReplayDecoderInfo(
            run.Target.AdapterName,
            CaptureReplayMetadataRunner.SupportLevel,
            run.Target.ProductVersion,
            run.Target.ProductBuild,
            run.Target.ProductSku,
            run.Target.CompatibilityProfile,
            run.SourceSchema);
        var producer = new CaptureProducerInfo(
            String(root, "nsight_version", 64),
            String(root, "nsight_version_build_id", 64),
            String(root, "os_information", 512),
            String(root, "primary_gpu", 512),
            String(root, "driver_vendor", 128),
            String(root, "driver_version", 128));

        return new(
            artifact.ToContract(),
            decoder,
            producer,
            String(root, "uuid", 128),
            capturedFrame,
            primaryApi,
            graphicsApis,
            String(root, "process_name", 1024),
            String(root, "request_time", 128),
            String(root, "resolution", 128),
            nonPortable,
            hasUnsupportedOperation,
            [
                "capture identity and producer metadata",
                "captured API function stream",
                "captured API object catalog",
            ]);
    }

    internal static bool ProjectHasUnsupportedOperations(JsonElement root)
    {
        Require(root.ValueKind == JsonValueKind.Object,
            "Capture metadata root is not an object.");
        RequireUniqueProperties(root, "capture metadata");
        Require(Int32(root, "metadata_version") == 1,
            "Capture metadata version is not 1.");
        return Boolean(root, "has_unsupported_operation");
    }

    internal static CaptureEventsValue ProjectEvents(
        JsonElement root,
        int cursor,
        int limit,
        string? nameContains)
    {
        Require(root.ValueKind == JsonValueKind.Array,
            "Capture function metadata root is not an array.");
        var all = new List<CaptureEventFact>(root.GetArrayLength());
        var eventIndexes = new HashSet<int>();
        var sourceOrdinal = 0;
        var lastEventIndex = -1;
        foreach (var item in root.EnumerateArray())
        {
            Require(item.ValueKind == JsonValueKind.Object,
                "A capture function entry is not an object.");
            RequireUniqueProperties(item, $"capture function {sourceOrdinal}");
            var eventIndex = Int32(item, "event_index");
            var threadIndex = Int32(item, "thread_index");
            Require(eventIndex >= 0 && threadIndex >= 0,
                "Capture function indexes must be non-negative.");
            Require(eventIndexes.Add(eventIndex) && eventIndex > lastEventIndex,
                "Capture function event indexes are duplicated or out of source order.");
            lastEventIndex = eventIndex;

            long? sequenceId = null;
            var availability = "absent";
            if (item.TryGetProperty("sequence_id", out var sequence))
            {
                long parsedSequence = 0;
                Require(sequence.ValueKind == JsonValueKind.Number &&
                    sequence.TryGetInt64(out parsedSequence) && parsedSequence >= 0,
                    "A capture function sequence_id is invalid.");
                sequenceId = parsedSequence;
                availability = "available";
            }
            all.Add(new(
                sourceOrdinal++,
                eventIndex,
                String(item, "function_name", 1024),
                threadIndex,
                sequenceId,
                availability));
        }

        IEnumerable<CaptureEventFact> filtered = all;
        if (!string.IsNullOrEmpty(nameContains))
        {
            filtered = filtered.Where(item => item.FunctionName.Contains(
                nameContains, StringComparison.OrdinalIgnoreCase));
        }
        var matches = filtered.ToArray();
        return new(Page(matches, cursor, limit));
    }

    internal static CaptureObjectsValue ProjectObjects(
        JsonElement root,
        int cursor,
        int limit,
        IReadOnlyList<string> exactTypes,
        string? nameContains)
    {
        Require(root.ValueKind == JsonValueKind.Array,
            "Capture object metadata root is not an array.");
        var all = new List<CaptureObjectFact>(root.GetArrayLength());
        var uidOccurrences = new Dictionary<long, int>();
        var typeCounts = new Dictionary<(string Api, string Type), (int Ordinal, int Count)>();
        var sourceOrdinal = 0;
        foreach (var item in root.EnumerateArray())
        {
            Require(item.ValueKind == JsonValueKind.Object,
                "A capture object entry is not an object.");
            RequireUniqueProperties(item, $"capture object {sourceOrdinal}");
            var uid = Int64(item, "uid");
            Require(uid >= 0, "Capture object UIDs must be non-negative.");
            uidOccurrences.TryGetValue(uid, out var uidOccurrence);
            uidOccurrences[uid] = checked(uidOccurrence + 1);
            var api = String(item, "api", 128);
            var type = String(item, "type_name", 512);
            var objectName = String(item, "object_name", 16_384, allowEmpty: true);
            var accessFlags = UInt64(item, "access_flags");

            var key = (api, type);
            if (typeCounts.TryGetValue(key, out var count))
            {
                typeCounts[key] = (count.Ordinal, checked(count.Count + 1));
            }
            else
            {
                typeCounts.Add(key, (typeCounts.Count, 1));
            }
            all.Add(new(sourceOrdinal++, uid, uidOccurrence, api, type, objectName, accessFlags));
        }

        IEnumerable<CaptureObjectFact> filtered = all;
        if (exactTypes.Count > 0)
        {
            var selected = exactTypes.ToHashSet(StringComparer.Ordinal);
            filtered = filtered.Where(item => selected.Contains(item.TypeName));
        }
        if (!string.IsNullOrEmpty(nameContains))
        {
            filtered = filtered.Where(item => item.ObjectName.Contains(
                nameContains, StringComparison.OrdinalIgnoreCase));
        }
        var matches = filtered.ToArray();
        var catalog = typeCounts
            .OrderBy(pair => pair.Value.Ordinal)
            .Select(pair => new CaptureObjectTypeCount(
                pair.Value.Ordinal, pair.Key.Api, pair.Key.Type, pair.Value.Count))
            .ToArray();
        return new(catalog, Page(matches, cursor, limit));
    }

    private static Page<T> Page<T>(IReadOnlyList<T> items, int cursor, int limit)
    {
        var page = cursor >= items.Count
            ? []
            : items.Skip(cursor).Take(limit).ToArray();
        var end = (long)cursor + page.Length;
        int? next = end < items.Count ? checked(cursor + page.Length) : null;
        return new(page, cursor, limit, items.Count, page.Length, next is not null, next);
    }

    private static JsonElement Property(JsonElement item, string name)
    {
        Require(item.TryGetProperty(name, out var value),
            $"Required capture metadata field '{name}' is missing.");
        return value;
    }

    private static string String(
        JsonElement item,
        string name,
        int maximumLength,
        bool allowEmpty = false)
    {
        var value = Property(item, name);
        Require(value.ValueKind == JsonValueKind.String,
            $"Capture metadata field '{name}' is not a string.");
        return Bounded(value.GetString()!, name, maximumLength, allowEmpty);
    }

    private static string Bounded(
        string value,
        string name,
        int maximumLength,
        bool allowEmpty)
    {
        Require(value.Length <= maximumLength && (allowEmpty || value.Length > 0),
            $"Capture metadata field '{name}' has invalid length.");
        return value;
    }

    private static int Int32(JsonElement item, string name)
    {
        var value = Property(item, name);
        var result = 0;
        Require(value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out result),
            $"Capture metadata field '{name}' is not a 32-bit integer.");
        return result;
    }

    private static long Int64(JsonElement item, string name)
    {
        var value = Property(item, name);
        long result = 0;
        Require(value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out result),
            $"Capture metadata field '{name}' is not a 64-bit integer.");
        return result;
    }

    private static ulong UInt64(JsonElement item, string name)
    {
        var value = Property(item, name);
        ulong result = 0;
        Require(value.ValueKind == JsonValueKind.Number && value.TryGetUInt64(out result),
            $"Capture metadata field '{name}' is not an unsigned 64-bit integer.");
        return result;
    }

    private static bool Boolean(JsonElement item, string name)
    {
        var value = Property(item, name);
        Require(value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            $"Capture metadata field '{name}' is not a boolean.");
        return value.GetBoolean();
    }

    private static void RequireUniqueProperties(JsonElement item, string name)
    {
        var properties = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in item.EnumerateObject())
        {
            Require(properties.Add(property.Name),
                $"{name} contains duplicate field '{property.Name}'.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new CaptureMetadataSchemaException(message);
    }
}
