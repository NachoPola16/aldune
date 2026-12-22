using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace Aldune.Windowing;

/// <summary>
/// Relieve de Windows 95 sobre una pieza (tarjeta, cápsula, pie, botón, ventana): claro arriba e
/// izquierda, oscuro abajo y derecha (al revés si está hundida). Solo pinta con la piel de bordes
/// <c>Bevel</c>; con la de siempre no dibuja nada. Va encima de la pieza y no recibe el ratón. Un
/// elemento propio y no dos Border superpuestos: un Border tiene un solo color de borde.
/// </summary>
public sealed class BevelEdge : FrameworkElement
{
    public static readonly DependencyProperty SunkenProperty = DependencyProperty.Register(
        nameof(Sunken), typeof(bool), typeof(BevelEdge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// The straight relief only fits square pieces: on a rounded one it sticks out of the corners (the dark Windows look kept its square
    /// edges after turning «square corners» off). So by default it is not drawn while the corners are rounded; set it to false only for a
    /// piece whose corners stay square whatever the setting.
    /// </summary>
    public static readonly DependencyProperty OnlyWhenSquareProperty = DependencyProperty.Register(
        nameof(OnlyWhenSquare), typeof(bool), typeof(BevelEdge), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>A piece of the dock: its corners are the dock's (a setting of its own), not the app's.</summary>
    public static readonly DependencyProperty InDockProperty = DependencyProperty.Register(
        nameof(InDock), typeof(bool), typeof(BevelEdge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool InDock { get => (bool)GetValue(InDockProperty); set => SetValue(InDockProperty, value); }

    public static readonly DependencyProperty EdgeThicknessProperty = DependencyProperty.Register(
        nameof(EdgeThickness), typeof(double), typeof(BevelEdge), new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Sombra aparte: la cara del botón lleva un contorno uniforme de 1 px (igual por los cuatro lados, así el icono queda centrado en ella) y el oscuro
    /// del relieve se dibuja FUERA, abajo y a la derecha, como una sombra dura. Para botones de icono; los de texto conservan el relieve clásico.
    /// </summary>
    public static readonly DependencyProperty ShadowOutsideProperty = DependencyProperty.Register(
        nameof(ShadowOutside), typeof(bool), typeof(BevelEdge), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool ShadowOutside { get => (bool)GetValue(ShadowOutsideProperty); set => SetValue(ShadowOutsideProperty, value); }

    public bool Sunken { get => (bool)GetValue(SunkenProperty); set => SetValue(SunkenProperty, value); }
    public bool OnlyWhenSquare { get => (bool)GetValue(OnlyWhenSquareProperty); set => SetValue(OnlyWhenSquareProperty, value); }
    public double EdgeThickness { get => (double)GetValue(EdgeThicknessProperty); set => SetValue(EdgeThicknessProperty, value); }

    public BevelEdge()
    {
        IsHitTestVisible = false;
        // Suscripción solo mientras está en pantalla: SkinState vive toda la app y retendría cada
        // pestaña que se ha pintado alguna vez.
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    // _subscribed: un Loaded sin su Unloaded no debe suscribir dos veces (el -= solo quita una).
    private bool _subscribed;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed) return;
        _subscribed = true;
        SkinState.Current.PropertyChanged += OnSkinChanged;
        ThemeManager.Changed += InvalidateVisual;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) return;
        _subscribed = false;
        SkinState.Current.PropertyChanged -= OnSkinChanged;
        ThemeManager.Changed -= InvalidateVisual;
    }

    private void OnSkinChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        var state = SkinState.Current;
        if (!state.Bevel || (OnlyWhenSquare && !(InDock ? state.DockSquare : state.Square))) return;
        if (TryFindResource("AlduneBevelLightBrush") is not Brush light ||
            TryFindResource("AlduneBevelDarkBrush") is not Brush dark) return;
        if (Sunken) (light, dark) = (dark, light);

        double t = EdgeThickness, w = ActualWidth, h = ActualHeight;
        if (w < 2 * t || h < 2 * t) return;
        if (ShadowOutside)
        {
            // Contorno de 1 px por dentro, uniforme; la sombra, por fuera y sin tocar la cara.
            dc.DrawRectangle(light, null, new Rect(0, 0, w, 1));
            dc.DrawRectangle(light, null, new Rect(0, h - 1, w, 1));
            dc.DrawRectangle(light, null, new Rect(0, 1, 1, h - 2));
            dc.DrawRectangle(light, null, new Rect(w - 1, 1, 1, h - 2));
            dc.DrawRectangle(dark, null, new Rect(t, h, w, t));
            dc.DrawRectangle(dark, null, new Rect(w, t, t, h - t));
            return;
        }
        dc.DrawRectangle(light, null, new Rect(0, 0, w, t));
        dc.DrawRectangle(light, null, new Rect(0, 0, t, h));
        dc.DrawRectangle(dark, null, new Rect(0, h - t, w, t));
        dc.DrawRectangle(dark, null, new Rect(w - t, 0, t, h));
    }
}
