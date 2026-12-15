using System.Globalization;

namespace MinerSearch.Avalonia.Services;

/// <summary>Простое сравнение версий вида v1.5.1 / 1.5.2 / 1.5.0.0 (+ build metadata).</summary>
public sealed class SemanticVersion : IComparable<SemanticVersion>, IEquatable<SemanticVersion>
{
    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }
    public int Build { get; }
    public string PreRelease { get; }

    public SemanticVersion(int major, int minor, int patch, int build = 0, string preRelease = "")
    {
        Major = major; Minor = minor; Patch = patch; Build = build; PreRelease = preRelease ?? "";
    }

    public static bool TryParse(string? input, out SemanticVersion version)
    {
        version = new SemanticVersion(0, 0, 0);
        if (string.IsNullOrWhiteSpace(input)) return false;
        string text = input.Trim();
        if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase) || text.StartsWith("V", StringComparison.Ordinal))
            text = text[1..];
        int plus = text.IndexOf('+');
        if (plus >= 0) text = text[..plus];

        string pre = "";
        int dash = text.IndexOf('-');
        if (dash >= 0)
        {
            pre = text[(dash + 1)..].Trim();
            text = text[..dash];
        }
        if (string.IsNullOrEmpty(text)) return false;

        var parts = text.Split('.');
        if (parts.Length < 1 || parts.Length > 4) return false;
        var numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 0)
                return false;
            numbers[i] = n;
        }
        version = new SemanticVersion(numbers[0], numbers[1], numbers[2], numbers[3], pre);
        return true;
    }

    public int CompareTo(SemanticVersion? other)
    {
        if (other is null) return 1;
        int c = Major.CompareTo(other.Major);
        if (c != 0) return c;
        c = Minor.CompareTo(other.Minor);
        if (c != 0) return c;
        c = Patch.CompareTo(other.Patch);
        if (c != 0) return c;
        c = Build.CompareTo(other.Build);
        if (c != 0) return c;
        bool thisPre = !string.IsNullOrEmpty(PreRelease);
        bool otherPre = !string.IsNullOrEmpty(other.PreRelease);
        if (thisPre != otherPre) return thisPre ? -1 : 1; // prerelease ниже релиза
        return string.Compare(PreRelease, other.PreRelease, StringComparison.OrdinalIgnoreCase);
    }

    public bool Equals(SemanticVersion? other) => CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is SemanticVersion v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(Major, Minor, Patch, Build, PreRelease.ToLowerInvariant());
    public override string ToString() => $"{Major}.{Minor}.{Patch}" + (Build > 0 ? $".{Build}" : "") + (string.IsNullOrEmpty(PreRelease) ? "" : "-" + PreRelease);

    public static int Compare(string? left, string? right)
    {
        if (!TryParse(left, out var l)) return -1;
        if (!TryParse(right, out var r)) return 1;
        return l.CompareTo(r);
    }

    public static bool IsNewer(string? candidate, string? current)
    {
        if (!TryParse(candidate, out var c)) return false;
        if (!TryParse(current, out var cur)) return true;
        return c.CompareTo(cur) > 0;
    }
}
