using System.Text;
using System.Text.RegularExpressions;

namespace Aldune.Core;

/// <summary>
/// The preview line of a note without its Markdown marks. Display only: nothing here is stored or synced, and <see cref="NoteTitleHelper"/>
/// (the contract shared with Android) is not changed. Android's counterpart is android/text NotePreview.kt, with the same cases.
/// </summary>
public static partial class NotePreview
{
    /// <summary>Only this much of a note is read: a row shows one line, and the lists compute this for every note on every change.</summary>
    public const int ReadLimit = 1000;

    /// <summary>Follows the live Markdown setting: with it off the person sees their marks in the note, so the lists show them too.</summary>
    public static bool Markdown { get; set; } = true;

    [GeneratedRegex(@"^\s*(?:-{3,}|\*{3,}|_{3,})\s*$")]
    private static partial Regex Rule();

    [GeneratedRegex(@"^\s*\|?(?:\s*:?-{2,}:?\s*\|)+(?:\s*:?-{2,}:?\s*)?$")]
    private static partial Regex TableSeparator();

    [GeneratedRegex(@"^\s*(?:>[ \t]?)+(?=\S|$)")]
    private static partial Regex Quote();

    [GeneratedRegex(@"^\s*[-*+][ \t]+")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"!(?=\[[^\]]*]\()")]
    private static partial Regex ImageMark();

    /// <summary><see cref="NoteTitleHelper.GetTabPreview"/> over the text without marks.</summary>
    public static string TabPreview(string text, bool markdown)
    {
        var head = text.Length > ReadLimit ? text[..ReadLimit] : text;
        var preview = NoteTitleHelper.GetPreview(markdown ? Plain(head) : head);
        var (done, total) = TaskLines.Count(text);

        if (total == 0) return preview;
        return preview.Length == 0 ? $"{done}/{total}" : $"{done}/{total} · {preview}";
    }

    /// <summary><paramref name="text"/> without Markdown marks, with the same number of lines. Code inside a fence is left as it is.</summary>
    public static string Plain(string text)
    {
        var lines = text.Split('\n');
        bool fenced = false;
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].EndsWith('\r') ? lines[i][..^1] : lines[i];
            lines[i] = line;
            if (line.StartsWith("```", StringComparison.Ordinal)) { fenced = !fenced; continue; }
            if (fenced) continue;
            if (Rule().IsMatch(line) || TableSeparator().IsMatch(line)) { lines[i] = ""; continue; }
            line = Bullet().Replace(Quote().Replace(line, "", 1), "", 1);
            if (line.Length > 1 && line[0] == '|' && line[^1] == '|')
                line = string.Join(" ", line.Trim('|').Split('|').Select(cell => cell.Trim())).Trim();
            lines[i] = ImageMark().Replace(line, "");
        }

        // The same scanner that styles the editor says which characters are marks, so lists and editor always agree.
        var joined = string.Join("\n", lines);
        var result = new StringBuilder(joined.Length);
        foreach (var span in MarkdownLive.Parse(joined))
            if (!span.Style.HasFlag(MarkdownStyle.Marker)) result.Append(joined, span.Start, span.Length);
        return result.ToString();
    }
}
