using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Aldune.Core;

namespace Aldune.Windowing;

/// <summary>
/// The miniatures of the dock designs: each one drawn against the right edge of a small screen, so a design is chosen by seeing it. The colours are
/// resource references, so a change of look repaints them; the corners are the ones the dock would have now.
/// </summary>
public partial class SettingsWindow
{
    private const double MiniWidth = 126, MiniHeight = 78;

    private readonly List<(Canvas Canvas, DockDesign Design)> _dockMiniatures = [];

    private UIElement DockDesignCard(DockDesign design, string label)
    {
        var canvas = new Canvas { Width = MiniWidth, Height = MiniHeight, ClipToBounds = true };
        DrawDockDesign(canvas, design);
        _dockMiniatures.Add((canvas, design));
        var screen = new Border { Width = MiniWidth, Height = MiniHeight, Child = canvas, HorizontalAlignment = HorizontalAlignment.Left };
        screen.SetResourceReference(Border.BackgroundProperty, "AlduneGroundBrush");
        var name = new TextBlock { Text = label, Margin = new Thickness(2, 6, 2, 0), TextWrapping = TextWrapping.Wrap };
        name.SetResourceReference(TextBlock.ForegroundProperty, "AlduneTextBrush");
        return new StackPanel { Children = { screen, name } };
    }

    /// <summary>The corners changed (the dock's own or the whole app's): the miniatures are drawn again, without making the radios anew.</summary>
    private void RedrawDockMiniatures()
    {
        foreach (var (canvas, design) in _dockMiniatures) DrawDockDesign(canvas, design);
    }

    private void DrawDockDesign(Canvas canvas, DockDesign design)
    {
        canvas.Children.Clear();
        var corners = DockCorners.Resolve(DockDesigns.EffectiveCorners(design, _settings.DockCorners), _settings.CornersSquare);
        const string card = "AlduneAccentBrush", panel = "AlduneRaisedBrush", ink = "AlduneGroundBrush", text = "AlduneTextSoftBrush";
        // Neighbours in three strengths of the accent, like notes of three colours.
        double Shade(int i) => (i % 3) switch { 0 => 1, 1 => 0.7, _ => 0.45 };

        void Box(double x, double y, double w, double h, string brush, CornerRadius radius = default, double opacity = 1)
        {
            var box = new Border { Width = w, Height = h, CornerRadius = radius, Opacity = opacity };
            box.SetResourceReference(Border.BackgroundProperty, brush);
            Canvas.SetLeft(box, x);
            Canvas.SetTop(box, y);
            canvas.Children.Add(box);
        }
        // The radius of a piece of this height: the design's own unless the dock's corners are square or round.
        double Corner(double own, double height) => corners switch { DockCornerStyle.Square => 0, DockCornerStyle.Round => Math.Min(height / 2, 8), _ => own };
        CornerRadius Inner(double own, double height) => new(Corner(own, height), 0, 0, Corner(own, height)); // the side against the screen edge stays square
        void Line(double x, double y, double w, string brush, double opacity = 0.85) => Box(x, y, w, 2, brush, new CornerRadius(1), opacity);
        void Buttons(double centre, double y)
        {
            for (int i = -1; i <= 1; i++) Box(centre - 3 + i * 9, y, 6, 6, text, new CornerRadius(Corner(3, 6)), 0.7);
        }
        // Tabs one under another, with the row of buttons at their foot.
        void Tabs(int count, double w, double h, double gap, double radius, bool preview, double textAt)
        {
            double top = (MiniHeight - (count * h + (count - 1) * gap + 12)) / 2, x = MiniWidth - w;
            for (int i = 0; i < count; i++)
            {
                double y = top + i * (h + gap);
                Box(x, y, w, h, card, Inner(radius, h), Shade(i));
                Line(x + textAt, preview ? y + h / 2 - 3 : y + h / 2 - 1, w * 0.4, ink);
                if (preview) Line(x + textAt, y + h / 2 + 2, w * 0.6, ink, 0.5);
            }
            Buttons(x + w / 2, top + count * (h + gap) + 6 - gap);
        }

        switch (design)
        {
            case DockDesign.Compact: Tabs(4, 58, 12, 2, 3, preview: true, 6); break;
            case DockDesign.Round: Tabs(3, 72, 16, 3, 5, preview: true, 10); break;
            case DockDesign.Minimal: Tabs(4, 50, 9, 4, 3, preview: false, 6); break;
            case DockDesign.Rail:
                for (int i = 0; i < 4; i++)
                {
                    Box(66, 6 + i * 13, 60, 12, panel);
                    Box(66, 6 + i * 13, 3, 12, card, default, Shade(i));
                    Line(74, 11 + i * 13, 26, text);
                }
                Buttons(96, 66);
                break;
            case DockDesign.Chips:
                for (int i = 0; i < 3; i++)
                {
                    Box(62, 7 + i * 18, 64, 15, card, Inner(7.5, 15), Shade(i));
                    Box(65, 10 + i * 18, 9, 9, ink, new CornerRadius(Corner(4.5, 9)), 0.7);
                    Line(79, 14 + i * 18, 28, ink);
                }
                Buttons(94, 65);
                break;
            case DockDesign.Bookmarks:
                for (int i = 0; i < 3; i++)
                {
                    double y = 7 + i * 18;
                    var ribbon = new Polygon { Points = [new(66, y), new(126, y), new(126, y + 14), new(66, y + 14), new(59, y + 7)], Opacity = Shade(i) };
                    ribbon.SetResourceReference(Shape.FillProperty, card);
                    canvas.Children.Add(ribbon);
                    Line(74, y + 6, 28, ink);
                }
                Buttons(94, 65);
                break;
            case DockDesign.Handle:
                Box(58, 5, 68, 68, panel, Inner(6, 68));
                Line(65, 11, 22, text, 1);
                for (int i = 0; i < 4; i++)
                {
                    Box(65, 20 + i * 10, 5, 5, card, new CornerRadius(Corner(2.5, 5)), Shade(i));
                    Line(74, 21.5 + i * 10, i % 2 == 0 ? 34 : 26, text, 0.7);
                }
                Buttons(92, 63);
                break;
            case DockDesign.Grid:
                Box(54, 5, 72, 68, panel, Inner(6, 68));
                for (int i = 0; i < 6; i++)
                {
                    double x = 59 + i % 2 * 32, y = 10 + i / 2 * 17;
                    Box(x, y, 29, 14, card, new CornerRadius(Corner(3, 14)), Shade(i));
                    Line(x + 4, y + 4, 14, ink);
                }
                Buttons(90, 63);
                break;
            case DockDesign.Masonry:
                Box(54, 5, 72, 68, panel, Inner(6, 68));
                double[][] heights = [[19, 10, 13], [10, 21, 11]];
                for (int column = 0; column < 2; column++)
                {
                    double y = 10;
                    for (int i = 0; i < 3; i++)
                    {
                        double x = 59 + column * 32, h = heights[column][i];
                        Box(x, y, 29, h, card, new CornerRadius(Corner(3, h)), Shade(i + column));
                        Line(x + 4, y + 4, 14, ink);
                        if (h > 15) Line(x + 4, y + 9, 20, ink, 0.5);
                        y += h + 3;
                    }
                }
                Buttons(90, 63);
                break;
            case DockDesign.IndexTabs:
                Box(64, 5, 62, 68, panel, Inner(5, 68));
                for (int i = 0; i < 3; i++)
                {
                    double y = 9 + i * 17;
                    Box(55, y, 9, 14, card, Inner(3, 14), Shade(i));
                    Line(70, y + 3, 26, text, 1);
                    Line(70, y + 8, 40, text, 0.5);
                }
                Buttons(95, 63);
                break;
            default: Tabs(3, 74, 17, 3, 5, preview: true, 7); break;
        }
    }
}
