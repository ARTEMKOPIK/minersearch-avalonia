using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MinerSearch.Avalonia.Services;

/// <summary>Разбор version.json, SHA256SUMS.txt и нормализация хешей/тегов.</summary>
public static class UpdateManifestParser
{
    private static readonly Regex Hex64 = new("^[0-9a-fA-F]{64}$", RegexOptions.Compiled);

    public static string? NormalizeSha256(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string v = value.Trim();
        if (v.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) v = v[7..];
        // Иногда хеш сопровождается именем файла: "<hash>  MinerSearch.exe"
        int space = v.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
        if (space > 0) v = v[..space];
        v = v.Trim().ToLowerInvariant();
        return Hex64.IsMatch(v) ? v : null;
    }

    public static string NormalizeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return "";
        string t = tag.Trim();
        if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t[1..];
        int plus = t.IndexOf('+');
        if (plus >= 0) t = t[..plus];
        return t.Trim();
    }

    public static UpdateManifest? ParseVersionJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string version = GetString(root, "version");
            string tag = GetString(root, "tag");
            if (string.IsNullOrEmpty(version) && !string.IsNullOrEmpty(tag)) version = NormalizeTag(tag);
            version = NormalizeTag(version);
            if (string.IsNullOrEmpty(version)) return null;
            if (string.IsNullOrEmpty(tag)) tag = "v" + version;
            var manifest = new UpdateManifest
            {
                Version = version,
                Tag = tag,
                Asset = GetString(root, "asset"),
                Sha256 = NormalizeSha256(GetString(root, "sha256")) ?? "",
                PublishedAt = GetString(root, "published_at"),
                Notes = GetString(root, "notes"),
            };
            if (root.TryGetProperty("size", out var sizeEl))
            {
                if (sizeEl.ValueKind == JsonValueKind.Number && sizeEl.TryGetInt64(out long n)) manifest.Size = n;
                else if (sizeEl.ValueKind == JsonValueKind.String && long.TryParse(sizeEl.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long ns)) manifest.Size = ns;
            }
            return manifest;
        }
        catch
        {
            return null;
        }
    }

    public static string? ParseSha256Sums(string? text, params string?[] preferredNames)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            string? hash = NormalizeSha256(parts[0]);
            if (hash == null) continue;
            string name = parts[1].TrimStart('*').Trim();
            try { name = Path.GetFileName(name.Replace('\\', '/')); } catch { }
            if (!string.IsNullOrEmpty(name)) map[name] = hash;
        }
        foreach (string? preferred in preferredNames)
        {
            if (string.IsNullOrWhiteSpace(preferred)) continue;
            if (map.TryGetValue(preferred, out string? hash)) return hash;
        }
        return null;
    }

    public static string GetString(JsonElement obj, string name)
    {
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var el))
        {
            if (el.ValueKind == JsonValueKind.String) return el.GetString() ?? "";
            if (el.ValueKind == JsonValueKind.Number) return el.GetRawText();
        }
        return "";
    }
}
