using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NsightAnalyzer.Contracts;

namespace NsightAnalyzer.Adapters.NsightViewer2026_2;

internal sealed record ViewerSearchPathRequest(
    IReadOnlyList<string> ShaderDebugInfo,
    IReadOnlyList<string> ShaderSource)
{
    public bool IsEmpty => ShaderDebugInfo.Count == 0 && ShaderSource.Count == 0;
}

internal sealed record ViewerSearchPathApplication(
    string SettingsPath,
    IReadOnlyList<string> AddedShaderDebugInfo,
    IReadOnlyList<string> AddedShaderSource)
{
    public bool Changed => AddedShaderDebugInfo.Count > 0 || AddedShaderSource.Count > 0;
}

/// <summary>
/// The pinned Viewer resolves shader PDBs and HLSL sources only through its
/// "Tools > Options > Search Paths" lists, which it reads at startup from the
/// per-user Qt settings file. Each list is a checkable path list stored as two
/// QStringList variants (all paths, checked paths) in QSettings' escaped ini
/// form; a plain path string is not parsed and leaves the list empty.
/// This writes requested directories additively in exactly that form.
/// </summary>
internal static class ViewerSearchPathSettings
{
    public const string Section = "NomadCorePlugin.SearchPaths";
    public const string ShaderDebugInfoKey = "ShaderDebugInfo";
    public const string ShaderSourceKey = "ShaderSource";

    private static readonly string[] FingerprintKeys =
    [
        ShaderDebugInfoKey, "ShaderDebugInfoRecursiveSearch",
        ShaderSourceKey, "ShaderSourceRecursiveSearch",
    ];

    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NVIDIA Corporation",
        "NVIDIA Nsight Graphics.ini");

    /// <summary>
    /// Identifies the search-path settings a Viewer would read if started now.
    /// A session started under other settings resolves debug info differently.
    /// </summary>
    public static string Fingerprint()
    {
        string text;
        try
        {
            text = File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath, Encoding.UTF8) : string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "unreadable";
        }
        var material = string.Join('\n', FingerprintKeys.Select(key =>
            $"{key}={ReadValue(text, key) ?? "<absent>"}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..32];
    }

    public static (ViewerSearchPathApplication? Value, OperationError? Error) Apply(
        ViewerSearchPathRequest request)
    {
        var debugInfo = new List<string>();
        var sources = new List<string>();
        foreach (var (input, target) in request.ShaderDebugInfo.Select(path => (path, debugInfo))
                     .Concat(request.ShaderSource.Select(path => (path, sources))))
        {
            string full;
            try
            {
                full = Path.GetFullPath(input);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return (null, Invalid(input));
            }
            if (!Directory.Exists(full))
            {
                return (null, Invalid(input));
            }
            target.Add(full.Replace('\\', '/').TrimEnd('/'));
        }

        var path = SettingsPath;
        string text;
        try
        {
            text = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : string.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, new(ErrorCategory.Unavailable, "viewer.search_paths_unwritable",
                "The Viewer settings file could not be read.", exception.GetType().Name));
        }

        var addedDebugInfo = new List<string>();
        var addedSource = new List<string>();
        foreach (var (key, requested, added) in new[]
                 {
                     (ShaderDebugInfoKey, debugInfo, addedDebugInfo),
                     (ShaderSourceKey, sources, addedSource),
                 })
        {
            if (requested.Count == 0)
            {
                continue;
            }
            var raw = ReadValue(text, key) ?? string.Empty;
            var lists = Decode(raw);
            if (lists is null)
            {
                // Not the Viewer's own format (for example a hand-written plain
                // path, which the Viewer ignores). Never overwrite it silently.
                return (null, new(ErrorCategory.Unavailable, "viewer.search_paths_unrecognized",
                    $"The Viewer setting {Section}/{key} is not in the Viewer's checkable path-list format.",
                    $"settings={path}; set it once in Tools > Options > Search Paths or clear the value"));
            }
            var (all, enabled) = lists.Value;
            foreach (var directory in requested)
            {
                var changed = false;
                if (!all.Contains(directory, StringComparer.OrdinalIgnoreCase))
                {
                    all.Add(directory);
                    changed = true;
                }
                if (!enabled.Contains(directory, StringComparer.OrdinalIgnoreCase))
                {
                    enabled.Add(directory);
                    changed = true;
                }
                if (changed)
                {
                    added.Add(directory);
                }
            }
            if (added.Count > 0)
            {
                text = WriteValue(text, key, Encode(all, enabled));
            }
        }

        if (addedDebugInfo.Count + addedSource.Count > 0)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
                File.WriteAllText(temporary, text, new UTF8Encoding(false));
                File.Move(temporary, path, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return (null, new(ErrorCategory.Unavailable, "viewer.search_paths_unwritable",
                    "The Viewer settings file could not be written.", exception.GetType().Name));
            }
        }
        return (new(path, addedDebugInfo, addedSource), null);
    }

    private static OperationError Invalid(string input) => new(
        ErrorCategory.InvalidInput, "cli.search_path_invalid",
        "A shader search path must be an existing directory.", $"path={input}");

    internal static string? ReadValue(string text, string key)
    {
        var inSection = false;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith('['))
            {
                inSection = line == $"[{Section}]";
                continue;
            }
            if (inSection && line.StartsWith(key + "=", StringComparison.Ordinal))
            {
                return line[(key.Length + 1)..];
            }
        }
        return null;
    }

    internal static string WriteValue(string text, string key, string value)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Length == 0 ? new List<string>() : text.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var header = lines.FindIndex(line => line == $"[{Section}]");
        if (header < 0)
        {
            if (lines.Count > 0 && lines[^1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }
            if (lines.Count > 0)
            {
                lines.Add(string.Empty);
            }
            lines.Add($"[{Section}]");
            lines.Add($"{key}={value}");
            lines.Add(string.Empty);
            return string.Join(newline, lines);
        }
        for (var index = header + 1; index < lines.Count && !lines[index].StartsWith('['); index++)
        {
            if (lines[index].StartsWith(key + "=", StringComparison.Ordinal))
            {
                lines[index] = $"{key}={value}";
                return string.Join(newline, lines);
            }
        }
        lines.Insert(header + 1, $"{key}={value}");
        return string.Join(newline, lines);
    }

    /// <summary>Encodes [all, checked] the way the Viewer's QSettings writes it.</summary>
    internal static string Encode(IReadOnlyList<string> all, IReadOnlyList<string> enabled) =>
        $"{IniEscape(StringListVariant(all))}, {IniEscape(StringListVariant(enabled))}";

    /// <summary>
    /// Decodes an empty value or the Viewer's two-element list. Anything else is
    /// unrecognized (null).
    /// </summary>
    internal static (List<string> All, List<string> Enabled)? Decode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "@Invalid()")
        {
            return ([], []);
        }
        var elements = IniUnescapeList(raw);
        if (elements is null || elements.Count != 2)
        {
            return null;
        }
        var all = ParseStringListVariant(elements[0]);
        var enabled = ParseStringListVariant(elements[1]);
        return all is null || enabled is null ? null : (all, enabled);
    }

    private static string StringListVariant(IReadOnlyList<string> items)
    {
        var bytes = new List<byte>();
        void UInt32(uint value)
        {
            Span<byte> buffer = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
            bytes.AddRange(buffer.ToArray());
        }
        UInt32(11); // QMetaType::QStringList
        UInt32((uint)items.Count);
        foreach (var item in items)
        {
            var utf16 = Encoding.BigEndianUnicode.GetBytes(item);
            UInt32((uint)utf16.Length);
            bytes.AddRange(utf16);
        }
        return "@Variant(" + new string(bytes.Select(value => (char)value).ToArray()) + ")";
    }

    private static List<string>? ParseStringListVariant(string element)
    {
        if (!element.StartsWith("@Variant(", StringComparison.Ordinal) || !element.EndsWith(')'))
        {
            return null;
        }
        var payload = element["@Variant(".Length..^1];
        if (payload.Any(ch => ch > 0xFF))
        {
            return null;
        }
        var bytes = payload.Select(ch => (byte)ch).ToArray();
        var offset = 0;
        bool Read(out uint value)
        {
            value = 0;
            if (offset + 4 > bytes.Length) return false;
            value = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4));
            offset += 4;
            return true;
        }
        if (!Read(out var type) || type != 11 || !Read(out var count) || count > 4096)
        {
            return null;
        }
        var result = new List<string>();
        for (var index = 0; index < count; index++)
        {
            if (!Read(out var length) || length == uint.MaxValue || length % 2 != 0 ||
                offset + length > bytes.Length)
            {
                return null;
            }
            result.Add(Encoding.BigEndianUnicode.GetString(bytes, offset, (int)length));
            offset += (int)length;
        }
        return offset == bytes.Length ? result : null;
    }

    // Mirrors QSettingsPrivate::iniEscapedString for a value starting with
    // "@Variant(" (bytes kept as Latin-1, never UTF-8 encoded).
    private static string IniEscape(string value)
    {
        var builder = new StringBuilder();
        var escapeNextIfDigit = false;
        var needsQuotes = false;
        foreach (var ch in value)
        {
            if (ch is ';' or ',' or '=')
            {
                needsQuotes = true;
            }
            if (escapeNextIfDigit && Uri.IsHexDigit(ch))
            {
                builder.Append("\\x").Append(((int)ch).ToString("x", CultureInfo.InvariantCulture));
                continue;
            }
            escapeNextIfDigit = false;
            switch (ch)
            {
                case '\0': builder.Append("\\0"); escapeNextIfDigit = true; break;
                case '\a': builder.Append("\\a"); break;
                case '\b': builder.Append("\\b"); break;
                case '\f': builder.Append("\\f"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                case '\v': builder.Append("\\v"); break;
                case '"':
                case '\\':
                    builder.Append('\\').Append(ch);
                    break;
                default:
                    if (ch <= 0x1F || ch >= 0x7F)
                    {
                        builder.Append("\\x").Append(((int)ch).ToString("x", CultureInfo.InvariantCulture));
                        escapeNextIfDigit = true;
                    }
                    else
                    {
                        builder.Append(ch);
                    }
                    break;
            }
        }
        return needsQuotes ? $"\"{builder}\"" : builder.ToString();
    }

    // Mirrors QSettingsPrivate::iniUnescapedStringList for the escapes the
    // writer above (and Qt) produce; returns null on malformed input.
    private static List<string>? IniUnescapeList(string raw)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        var index = 0;
        var started = false;
        while (index < raw.Length)
        {
            var ch = raw[index];
            if (!inQuotes && !started && ch == ' ')
            {
                index++;
                continue;
            }
            started = true;
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                index++;
                continue;
            }
            if (ch == ',' && !inQuotes)
            {
                result.Add(current.ToString().TrimEnd());
                current.Clear();
                started = false;
                index++;
                continue;
            }
            if (ch != '\\')
            {
                current.Append(ch);
                index++;
                continue;
            }
            if (++index >= raw.Length)
            {
                return null;
            }
            var escape = raw[index];
            switch (escape)
            {
                case 'a': current.Append('\a'); index++; break;
                case 'b': current.Append('\b'); index++; break;
                case 'f': current.Append('\f'); index++; break;
                case 'n': current.Append('\n'); index++; break;
                case 'r': current.Append('\r'); index++; break;
                case 't': current.Append('\t'); index++; break;
                case 'v': current.Append('\v'); index++; break;
                case '"': case '\\': case '\'': case '?': current.Append(escape); index++; break;
                case 'x':
                {
                    index++;
                    var start = index;
                    while (index < raw.Length && Uri.IsHexDigit(raw[index])) index++;
                    if (index == start) return null;
                    current.Append((char)int.Parse(raw[start..index], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    break;
                }
                default:
                    if (escape is >= '0' and <= '7')
                    {
                        var start = index;
                        while (index < raw.Length && raw[index] is >= '0' and <= '7') index++;
                        current.Append((char)Convert.ToInt32(raw[start..index], 8));
                        break;
                    }
                    return null;
            }
        }
        if (inQuotes)
        {
            return null;
        }
        result.Add(current.ToString().TrimEnd());
        return result;
    }
}
