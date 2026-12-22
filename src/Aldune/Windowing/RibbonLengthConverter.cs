using System.Globalization;
using System.Windows.Data;
using Aldune.Core;

namespace Aldune.Windowing;

/// <summary>Length of the folded ribbon of a note in the Bookmarks dock design (see <see cref="DockDesigns.RibbonLength"/>).</summary>
public sealed class RibbonLengthConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Guid id ? DockDesigns.RibbonLength(id) : 0d;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
