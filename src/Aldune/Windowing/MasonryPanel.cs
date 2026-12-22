using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Aldune.Core;

namespace Aldune.Windowing;

/// <summary>Two columns of cards of different heights; where each one goes is decided by <see cref="MasonryLayout.Place"/>.</summary>
public sealed class MasonryPanel : Panel
{
    private const int ColumnCount = 2;
    private const double Gap = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        foreach (UIElement child in InternalChildren)
            child.Measure(new Size(width / ColumnCount, double.PositiveInfinity));

        double height = Places().Select((p, i) => p.Top + InternalChildren[i].DesiredSize.Height).DefaultIfEmpty(0).Max();
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double column = finalSize.Width / ColumnCount;
        var places = Places();
        for (int i = 0; i < places.Count; i++)
            InternalChildren[i].Arrange(new System.Windows.Rect(places[i].Column * column, places[i].Top, column, InternalChildren[i].DesiredSize.Height));
        return finalSize;
    }

    private IReadOnlyList<(int Column, double Top)> Places() =>
        MasonryLayout.Place(InternalChildren.Cast<UIElement>().Select(c => c.DesiredSize.Height).ToList(), ColumnCount, Gap);
}
