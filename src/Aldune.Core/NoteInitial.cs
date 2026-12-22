using System.Globalization;
using System.Text;

namespace Aldune.Core;

/// <summary>The character that stands for a note on a small chip.</summary>
public static class NoteInitial
{
    /// <summary>
    /// The first letter or digit of the label, upper case, skipping task boxes, punctuation and emoji; if there is none, the first text element
    /// (so a title that is only a symbol still shows something).
    /// </summary>
    public static string Of(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return "";
        foreach (var rune in label.EnumerateRunes())
            if (Rune.IsLetterOrDigit(rune))
                return Rune.ToUpper(rune, CultureInfo.CurrentCulture).ToString();
        return StringInfo.GetNextTextElement(label.Trim());
    }
}
