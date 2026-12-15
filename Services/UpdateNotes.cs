using System.Text;

namespace MinerSearch.Avalonia.Services;

public sealed class UpdateNoteLine
{
    public string Text { get; set; } = "";
    public bool IsBullet { get; set; }
    public string DisplayText => IsBullet ? "• " + Text : Text;
}

/// <summary>Разбивает текст «Что нового» (markdown/CHANGELOG/body релиза) на компактные строки для UI.</summary>
public static class UpdateNotesParser
{
    public static List<UpdateNoteLine> Parse(string? notes, int maxLines = 60)
    {
        var result = new List<UpdateNoteLine>();
        if (string.IsNullOrWhiteSpace(notes)) return result;

        bool inCodeBlock = false;
        string normalized = notes.Replace("\r\n", "\n").Replace('\r', '\n');
        foreach (string rawLine in normalized.Split('\n'))
        {
            if (result.Count >= maxLines) break;
            string trimmed = rawLine.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                inCodeBlock = !inCodeBlock;
                continue;
            }
            if (inCodeBlock || trimmed.Length == 0) continue;
            // Заголовки markdown (## Что нового) в компактном списке не показываем.
            if (trimmed.StartsWith("#", StringComparison.Ordinal)) continue;

            bool bullet = false;
            string text = trimmed;
            if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal) ||
                text.StartsWith("• ", StringComparison.Ordinal))
            {
                bullet = true;
                text = text[2..].Trim();
            }
            else if (text.StartsWith("### ", StringComparison.Ordinal)) text = text[4..].Trim();
            else if (text.StartsWith("## ", StringComparison.Ordinal)) text = text[3..].Trim();
            else if (text.StartsWith("# ", StringComparison.Ordinal)) text = text[2..].Trim();
            else if (text.StartsWith("> ", StringComparison.Ordinal)) text = text[2..].Trim();

            if (text.Length == 0) continue;
            // Убираем markdown-выделение **...**, чтобы текст читался в карточке.
            text = text.Replace("**", "").Replace("__", "");
            result.Add(new UpdateNoteLine { Text = text, IsBullet = bullet });
        }
        return result;
    }
}
