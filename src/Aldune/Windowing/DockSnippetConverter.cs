using System.Globalization;
using System.Windows.Data;

namespace Aldune.Windowing;

/// <summary>
/// The preview line of a dock tab: the same text as <see cref="NoteSnippetConverter"/> (and off when the preview is off in the settings), and empty as well
/// when the design in use shows only titles (Minimal). Only the dock window uses it, so «Manage notes» keeps its previews. Empty collapses the line and
/// centres the title, as for a note with no body.
/// </summary>
public sealed class DockSnippetConverter : IValueConverter
{
    /// <summary>Whether the design of the docks shows a preview. Set when a dock is built; every dock uses the same design.</summary>
    public static bool ShowsPreview { get; set; } = true;

    private readonly NoteSnippetConverter _inner = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ShowsPreview ? _inner.Convert(value, targetType, parameter, culture) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
