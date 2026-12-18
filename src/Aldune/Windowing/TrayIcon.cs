using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using Aldune;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>
/// El icono de Aldune en la bandeja del sistema.
///
/// Antes de esto la app no tenía forma de cerrarse ni de configurarse: se lanzaba a mano y se
/// cerraba matando el proceso. Un dock sin ventana propia necesita algún sitio donde vivir, y la
/// bandeja es el sitio convenido en Windows para exactamente eso.
///
/// Usa <c>System.Windows.Forms.NotifyIcon</c> (de ahí <c>UseWindowsForms</c> en el csproj). WPF no
/// trae nada equivalente, y el envoltorio de WinForms es notablemente menos código que hablar con
/// <c>Shell_NotifyIcon</c> por P/Invoke.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly AppCoordinator _coordinator;

    /// <summary>El NotifyIcon que ya crea esta clase, reutilizado por ReminderScheduler para avisar
    /// de recordatorios — un segundo icono de bandeja sería confuso.</summary>
    internal NotifyIcon Icon => _icon;

    internal TrayIcon(AppCoordinator coordinator, Action? checkForUpdates = null)
    {
        _coordinator = coordinator;

        var menu = new ContextMenuStrip
        {
            // El renderer por defecto de WinForms es gris claro y con bordes de otra epoca. Con
            // uno propio el menu usa los mismos tonos que el dock y el gestor.
            Renderer = new AccentMenuRenderer(new DarkMenuColors()),
            // ShowImageMargin TIENE que quedarse en true: en WinForms la marca de verificación se
            // dibuja precisamente en ese margen, así que apagarlo (que era lo que había, por
            // estética) dejaba "Abrir al iniciar sesión" funcionando a ciegas — se activaba de
            // verdad, pero sin nada que lo dijera.
            ShowImageMargin = true,
            BackColor = Ground,
            ForeColor = Ink
        };
        menu.Items.Add(new ToolStripMenuItem(Strings.TrayNewNote, null, (_, _) => _coordinator.CreateAndOpenNote()));
        menu.Items.Add(new ToolStripMenuItem(Strings.LinkedOpenFile, null, (_, _) => _coordinator.ShowOpenLinkedFileDialog(null)));
        // Search from the tray: with no dock button for it and the shortcut unknown to most, finding a note took Manage notes and typing.
        menu.Items.Add(new ToolStripMenuItem(Strings.TrayFindNote, null, (_, _) => _coordinator.OpenQuickFind()));
        menu.Items.Add(new ToolStripMenuItem(Strings.TrayManageNotes, null, (_, _) => _coordinator.OpenNotesManager()));
        menu.Items.Add(new ToolStripMenuItem(Strings.HowToUseButton, null, (_, _) => _coordinator.ShowHowToUse(null)));
        menu.Items.Add(new ToolStripSeparator());

        // Ocultar el dock. Es la salida para las pantallas completas que Windows no reporta como
        // tales (vídeo a pantalla completa en el navegador), donde el dock se queda encima. El texto
        // dice la acción que hará el clic, no el estado: "Ocultar el dock" cuando está a la vista y
        // "Mostrar el dock" cuando está oculto — la marca de verificación invertida que había antes
        // obligaba a interpretarla.
        var hideDockItem = new ToolStripMenuItem(Strings.TrayToggleDock) { CheckOnClick = false };
        hideDockItem.Click += (_, _) => _coordinator.ToggleDocksVisible();
        menu.Items.Add(hideDockItem);
        // El texto se refresca al abrir el menú en vez de por evento: es gratis, y así no hay forma
        // de que se quede desincronizado (el atajo global Ctrl+Alt+H también oculta el dock, sin
        // pasar por aquí).
        menu.Opening += (_, _) =>
        {
            hideDockItem.Text = _coordinator.DocksVisible ? Strings.TrayToggleDock : Strings.TrayShowDock;
            // BackColor y ForeColor se fijaban solo al construir, y el renderer lee la paleta al pintar: con otro aspecto
            // (XP claro, o un cambio posterior) el cuerpo quedaba con los colores viejos y el margen y el resalte con los
            // nuevos (cuerpo oscuro, franja beige y «Salir» ilegible). Se releen cada vez que se abre.
            menu.BackColor = Ground;
            menu.ForeColor = Ink;
        };
        menu.Items.Add(new ToolStripSeparator());
        // "Ajustes…" en vez del interruptor de arranque suelto: ya son dos ajustes (arranque y
        // atajo global) y van a ser mas, y un menu contextual no es sitio para configurar nada.
        menu.Items.Add(new ToolStripMenuItem(Strings.TraySettings, null, (_, _) => _coordinator.OpenSettings()));
        if (checkForUpdates is not null)
            menu.Items.Add(new ToolStripMenuItem(Strings.TrayCheckForUpdates, null, (_, _) => checkForUpdates()));
        menu.Items.Add(new ToolStripSeparator());
        // Shutdown de WPF, no Application.Exit de WinForms: el bucle de mensajes lo lleva WPF, y
        // ademas "Application" seria ambiguo entre los dos espacios de nombres.
        menu.Items.Add(new ToolStripMenuItem(Strings.TrayExit, null,
            (_, _) => System.Windows.Application.Current.Shutdown()));

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = AppInfo.DisplayVersion,
            Visible = true,
            ContextMenuStrip = menu
        };

        // Doble clic al icono abre el gestor, que es la única ventana "de verdad" de la app.
        _icon.DoubleClick += (_, _) => _coordinator.OpenNotesManager();
    }

    // Se leen al pintar, no al construir: el menú sigue al modo claro u oscuro sin recrearse.
    private static Color Ground => Palette("Ground");
    private static Color Ink => Palette("Text");
    private static Color Palette(string token) => ColorTranslator.FromHtml(ThemeManager.Color(token));

    /// <summary>
    /// Paints the hovered row itself: the colour table's <c>MenuItemBorder</c> is not what draws the outline on current Windows (it came out
    /// as the system blue whatever the table said), so the fill and a 1 px outline in the look's accent are drawn here. The accent is the
    /// slot the user changes per look in Settings, so a custom colour reaches this menu too.
    /// </summary>
    private sealed class AccentMenuRenderer(ProfessionalColorTable table) : ToolStripProfessionalRenderer(table)
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            if (!item.IsOnDropDown || !item.Selected || !item.Enabled)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }

            var bounds = new Rectangle(2, 0, item.Width - 4, item.Height - 1);
            using var fill = new SolidBrush(Palette("Hover"));
            using var outline = new Pen(Palette("Accent"));
            e.Graphics.FillRectangle(fill, bounds);
            e.Graphics.DrawRectangle(outline, bounds);
        }
    }

    /// <summary>Paleta del menu, a juego con el resto de la app.</summary>
    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Ground;
        // Hover de las filas: sin degradado (los gradientes del renderer por defecto son los que
        // hacen que un item "encendido" parezca de otro tema) y con el mismo tono que usa el dock
        // para sus menús (#4E4840). The outline of the hovered row comes from the palette accent, the slot the
        // user changes per look in Settings: before it was a fixed grey that ignored the custom colour.
        public override Color MenuItemSelected => Palette("Hover");
        public override Color MenuItemSelectedGradientBegin => Palette("Hover");
        public override Color MenuItemSelectedGradientEnd => Palette("Hover");
        public override Color MenuItemBorder => Palette("Accent");
        public override Color MenuBorder => Palette("Raised");
        public override Color ImageMarginGradientBegin => Ground;
        public override Color ImageMarginGradientMiddle => Ground;
        public override Color ImageMarginGradientEnd => Ground;
        public override Color SeparatorDark => Palette("Raised");
        public override Color SeparatorLight => Palette("Raised");
        // El hover de una fila marcada (Checked) pinta encima con estos dos: sin ellos, la marca de
        // verificación sobre "Ocultar el dock" se leía sobre el gris del tema de sistema.
        public override Color CheckBackground => Palette("Hover");
        public override Color CheckSelectedBackground => Palette("Hover");
        public override Color ButtonSelectedHighlight => Palette("Hover");
        public override Color ButtonSelectedGradientBegin => Palette("Hover");
        public override Color ButtonSelectedGradientEnd => Palette("Hover");
        public override Color ButtonSelectedBorder => Color.Transparent;
    }

    private static System.Drawing.Icon LoadIcon()
    {
        // Del recurso incrustado y al tamaño pequeño del sistema (16 px al 100 %, 20 al 125 %…): así
        // Windows elige la imagen del .ico dibujada para ese tamaño, más nítida que reducir la de 32.
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("Aldune.aldune.ico");
        if (stream is not null) return new System.Drawing.Icon(stream, SystemInformation.SmallIconSize);

        // Respaldo: el icono del ejecutable (ApplicationIcon en el csproj).
        var path = Environment.ProcessPath;
        if (path is not null)
        {
            var extracted = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (extracted is not null) return extracted;
        }
        return SystemIcons.Application;
    }

    public void Dispose()
    {
        // Sin esto el icono se queda "fantasma" en la bandeja hasta que pasas el ratón por encima:
        // el shell no sabe que el proceso murió hasta que intenta hablar con él.
        _icon.Visible = false;
        _icon.Dispose();
    }
}
