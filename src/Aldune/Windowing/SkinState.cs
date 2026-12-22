using System.ComponentModel;
using Aldune.Core;

namespace Aldune.Windowing;

/// <summary>
/// La piel activa, para los DataTrigger de las plantillas
/// (<c>{Binding Card, Source={x:Static local:SkinState.Current}}</c>). Lo que es un recurso (fuentes,
/// degradado) lo pone <see cref="ThemeManager"/>; lo que decide qué piezas se ven (franja, onda,
/// relieve, botones cuadrados) se lee de aquí y cambia en vivo.
/// </summary>
public sealed class SkinState : INotifyPropertyChanged
{
    public static SkinState Current { get; } = new();

    private AppSkin _skin = AppSkin.Default;
    private bool _square, _dockSquare;

    public AppSkin Skin
    {
        get => _skin;
        internal set { if (_skin == value) return; _skin = value; Raise(); }
    }

    /// <summary>Esquinas rectas de la app: notas, gestor y ajustes. El dock tiene las suyas (<see cref="DockSquare"/>).</summary>
    public bool Square
    {
        get => _square;
        internal set { if (_square == value) return; _square = value; Raise(); }
    }

    /// <summary>Square corners of the dock: its buttons turn into squares and its pieces take the straight relief.</summary>
    public bool DockSquare
    {
        get => _dockSquare;
        internal set { if (_dockSquare == value) return; _dockSquare = value; Raise(); }
    }

    public SkinCard Card => _skin.Card;
    public bool Bevel => _skin.Border == SkinBorder.Bevel;
    public bool GradientTitleBar => _skin.TitleBar != SkinTitleBar.Plain;
    public bool PromptLine => _skin.PromptLine;
    public bool Gloss => _skin.Gloss;

    public event PropertyChangedEventHandler? PropertyChanged;

    // string.Empty: cambian a la vez todas las propiedades derivadas.
    private void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
