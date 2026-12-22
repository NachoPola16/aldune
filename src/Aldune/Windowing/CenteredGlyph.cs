using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aldune.Windowing;

/// <summary>
/// One letter, number or icon placed by what is drawn and not by its text box. A TextBlock centres the line (ascent and descent included), so
/// inside a small disc a capital sits visibly low and a narrow glyph off to one side. Horizontally the ink is centred; vertically the capital
/// height is (the same baseline for every letter, so a row of discs stays level), or the ink itself with <see cref="CenterOnInk"/> for icons.
/// </summary>
public sealed class CenteredGlyph : Control
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(CenteredGlyph),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterOnInkProperty = DependencyProperty.Register(
        nameof(CenterOnInk), typeof(bool), typeof(CenteredGlyph), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public CenteredGlyph()
    {
        Focusable = false;
        IsTabStop = false;
        IsHitTestVisible = false;
        // A mirrored parent (the folded strip of a left dock) would mirror the drawing too.
        FlowDirection = FlowDirection.LeftToRight;
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool CenterOnInk
    {
        get => (bool)GetValue(CenterOnInkProperty);
        set => SetValue(CenterOnInkProperty, value);
    }

    private FormattedText Format() => new(Text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
        new Typeface(FontFamily, FontStyle, FontWeight, FontStretch), FontSize, Foreground, null, TextFormattingMode.Ideal,
        VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override Size MeasureOverride(Size constraint)
    {
        var text = Format();
        return new Size(Math.Ceiling(text.WidthIncludingTrailingWhitespace), Math.Ceiling(text.Height));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (string.IsNullOrEmpty(Text)) return;
        var text = Format();
        var ink = text.BuildGeometry(default).Bounds;
        if (ink.IsEmpty) return;

        double x = RenderSize.Width / 2 - (ink.X + ink.Width / 2);
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        double y = CenterOnInk
            ? RenderSize.Height / 2 - (ink.Y + ink.Height / 2)
            : RenderSize.Height / 2 - (text.Baseline - typeface.CapsHeight * FontSize / 2);
        drawingContext.DrawText(text, new Point(x, y));
    }
}
