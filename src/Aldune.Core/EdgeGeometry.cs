namespace Aldune.Core;

/// <summary>
/// Geometría del dock.
///
/// Dos invariantes que vienen de rondas anteriores y conviene no romper:
///
/// 1. <b>La ventana no cambia de tamaño nunca</b>: siempre ocupa <see cref="WindowRect"/>. Animar
///    Left/Top/Width/Height de un HWND obliga a WPF a rehacer el layout en cada frame intermedio,
///    y de ahí salía toda la familia de fallos que documenta docs/STATUS.md. Con un rectángulo
///    fijo, el layout se mide una vez a tamaño final y nunca en uno intermedio.
///
/// 2. <b>El abanico ocupa aproximadamente lo mismo haya las notas que haya</b>: las pestañas se
///    solapan conforme se acumulan (ver <see cref="PitchFor"/>), en vez de crecer sin parar o de
///    toparse dejando las sobrantes sin dibujar.
///
    /// Las tarjetas son <b>anchas y horizontales</b> en los cuatro bordes. En los laterales se apilan
    /// en vertical; arriba y abajo conservan esa misma tarjeta y crecen hacia dentro del monitor,
    /// en vez de intentar rotarla o comprimirla en una fila baja.
/// </summary>
public static class EdgeGeometry
{
    // --- Pestañas -----------------------------------------------------------------------------

    /// <summary>
    /// Alto de cada pestaña: dos líneas — el título y, debajo, las primeras palabras del cuerpo.
    ///
    /// Con una sola línea sobraban ~110px vacíos a la derecha del título. El hueco no era un
    /// problema de tamaño sino capacidad sin usar: la segunda línea convierte la pestaña en algo
    /// que dice qué hay dentro de la nota, no solo cómo se llama.
    /// </summary>
    public const double TabHeight = 52;

    /// <summary>
    /// Ancho de todas las pestañas. Uniforme: la pestaña viaja con la nota al abrirla y se
    /// convierte en su cabecera, así que anchos distintos darían cabeceras distintas.
    /// </summary>
    public const double TabWidth = 208;

    /// <summary>Hueco entre pestañas cuando caben todas sin solaparse.</summary>
    public const double TabGap = 8;

    /// <summary>Paso entre pestañas cuando caben todas.</summary>
    public const double NaturalPitch = TabHeight + TabGap; // 60

    /// <summary>
    /// Paso por debajo del cual la vista previa se esconde entera en vez de quedar cortada por la
    /// pestaña siguiente. Media línea de texto asomando parece un fallo de render, no una
    /// decisión: mejor enseñar solo el título, que es lo que no puede faltar.
    /// </summary>
    public const double PreviewVisiblePitch = TabHeight - 4;

    /// <summary>Si a este paso cabe la vista previa completa.</summary>
    public static bool ShowsPreview(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null) =>
        edge is EdgePosition.Top or EdgePosition.Bottom
            || PitchFor(area, edge, noteCount, metrics) >= (metrics ?? DockMetrics.Classic).PreviewVisiblePitch;

    /// <summary>
    /// Paso mínimo al solaparse. Es lo que queda visible de cada pestaña, y por tanto si se lee o
    /// no su título: por debajo de esto el abanico deja de decirte cuál es cuál, que es su único
    /// trabajo. Se reservan 32px para la franja superior, suficiente para que la línea del título no
    /// quede tapada por la siguiente tarjeta; cuando hay más solape se oculta solo la preview.
    /// </summary>
    public const double MinPitch = 32;

    /// <summary>Fracción del alto útil del monitor que el abanico desplegado puede ocupar.</summary>
    public const double MaxScreenFraction = 0.9;

    /// <summary>
    /// El abanico puede usar el espacio que permita el monitor, pero siempre deja sitio para las
    /// sombras, la botonera y el margen de seguridad del dock. Es lo máximo que puede medir el
    /// abanico desplegado, descontando lo que ocupan la fila de botones
    /// y el aire de la sombra. Es el presupuesto que reparte <see cref="PitchFor"/> **y** el tope al
    /// que se ciñe <see cref="WindowLength"/>: si no lo respetaran los dos, el abanico podría salir
    /// de la pantalla antes de que entrase en funcionamiento el scroll.
    /// </summary>
    public static double FanBudget(WorkingArea area, EdgePosition edge, DockMetrics? metrics = null)
    {
        var m = metrics ?? DockMetrics.Classic;
        double available = area.Height;
        double budget = available * MaxScreenFraction
            - m.FooterLength - m.TabShadowHeadroom;
        double fitBudget = available - ShadowMargin * 2
            - m.FooterLength - m.TabShadowHeadroom;

        // Nunca por debajo del mínimo: en una pantalla diminuta el presupuesto podría salir negativo
        // y arrastrar al resto de cálculos.
        return Math.Max(Math.Min(budget, fitBudget), m.NaturalPitch);
    }

    /// <summary>Paso real entre pestañas: se encoge conforme hay más notas.</summary>
    public static double PitchFor(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null)
    {
        var m = metrics ?? DockMetrics.Classic;
        if (m.Row) return m.NaturalPitch; // a row of pills scrolls, it never overlaps
        noteCount = m.Rows(noteCount);
        if (noteCount <= 1) return m.NaturalPitch;

        double budget = FanBudget(area, edge, m);

        // Sin solapar: la última se ve entera, las demás aportan un paso.
        double natural = (noteCount - 1) * m.NaturalPitch + m.TabHeight;
        if (natural <= budget) return m.NaturalPitch;

        double compressedPitch = (budget - m.TabHeight) / (noteCount - 1);

        // Mientras el solape siga siendo legible, aprovechamos el espacio del monitor. Si para
        // mantener todas las tarjetas dentro del presupuesto habría que bajar de MinPitch, dejamos
        // de comprimirlas: el ScrollViewer conserva las tarjetas a tamaño natural y se recorre el
        // resto. Así no aparecen títulos apretados ni tarjetas partidas por la activación del scroll.
        return compressedPitch < m.MinPitch ? m.NaturalPitch : Math.Max(compressedPitch, m.MinPitch);
    }

    /// <summary>Longitud del abanico desplegado.</summary>
    public static double TabStripLength(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null)
    {
        if (noteCount <= 0) return 0;
        var m = metrics ?? DockMetrics.Classic;
        return (m.Rows(noteCount) - 1) * PitchFor(area, edge, noteCount, m) + m.TabHeight;
    }

    // --- Reposo -------------------------------------------------------------------------------

    /// <summary>Ancho del guión de color de cada nota en reposo.</summary>
    public const double RestDashWidth = 12;

    /// <summary>Alto del guión de color de cada nota en reposo.</summary>
    public const double RestDashLength = 26;

    /// <summary>Hueco entre guiones en reposo.</summary>
    public const double RestGap = 5;

    /// <summary>Paso entre guiones en reposo.</summary>
    public const double RestPitch = RestDashLength + RestGap; // 31

    /// <summary>
    /// Ancho del contenedor que agrupa los guiones. Sin él, unos pasteles claros sueltos sobre un
    /// escritorio claro desaparecen: es lo que hace que la tira se lea como un objeto.
    /// </summary>
    public const double RestContainerWidth = 20;

    /// <summary>Separación del contenedor respecto al canto de la pantalla.</summary>
    public const double RestContainerInset = 5;

    /// <summary>Cuánto sobresale el contenedor del primer y último guión.</summary>
    public const double RestContainerPad = 5;

    /// <summary>
    /// Zona sensible al ratón en reposo: el contenedor más su separación del canto, más otro tanto
    /// de holgura por el lado libre. Cubre de sobra la tira visible, que es lo que se quiere — un
    /// objetivo de 20px de ancho pegado al borde es incómodo de acertar si la zona no perdona algo.
    /// </summary>
    public const double RestSliverWidth = RestContainerWidth + RestContainerInset * 2;

    /// <summary>Longitud de la tira de guiones en reposo: uno por nota.</summary>
    public static double RestStripLength(int noteCount)
    {
        if (noteCount <= 0) return 0;
        return noteCount * RestPitch - RestGap;
    }

    /// <summary>Longitud de la tira de reposo para el borde indicado.</summary>
    public static double RestStripLength(EdgePosition edge, int noteCount)
        => RestStripLength(noteCount);

    /// <summary>
    /// Cuántos guiones de reposo caben de verdad dentro de la ventana.
    ///
    /// La tira de reposo dibuja uno por nota y **no hace scroll** (no hay dónde: en reposo el dock
    /// es una tira estrecha en el canto). Antes esto se disimulaba porque la ventana crecía con el
    /// número de notas; en cuanto la ventana tiene tope (ver <see cref="FanBudget"/>), los guiones
    /// sobrantes se dibujarían fuera y quedarían recortados — y ya pasó una vez que un guion se veía
    /// pero caía fuera de la zona sensible al ratón (ver docs/STATUS.md). Mejor enseñar los que caben
    /// y ya está: la tira es un indicador de que hay notas, no un índice.
    /// </summary>
    public static int RestDashCapacity(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null)
    {
        double available = edge is EdgePosition.Top or EdgePosition.Bottom
            ? HorizontalWindowWidth(area, edge, noteCount, metrics)
            // En los laterales RestStrip vive dentro de ContentGrid, que deja ShadowMargin
            // arriba y abajo para la sombra. La ventana completa no es espacio útil: usarla aquí
            // admitía una pastilla más de la que luego podía medir el Border y la última quedaba
            // cortada por el viewport.
            : Math.Max(0, WindowLength(area, edge, noteCount, metrics) - ShadowMargin * 2);
        var m = metrics ?? DockMetrics.Classic;
        double usable = available - m.RestContainerPad * 2;
        if (usable <= 0) return 0;

        // n guiones ocupan n*pitch - gap.
        int capacity = (int)Math.Floor((usable + m.RestGap) / (m.RestDashLength + m.RestGap));
        return Math.Max(capacity, 0) * m.RestColumns;
    }

    /// <summary>Guiones que se dibujan de verdad: los que hay, acotados a los que caben.</summary>
    public static int VisibleRestDashes(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null) =>
        Math.Min((metrics ?? DockMetrics.Classic).SingleRestMark ? Math.Min(noteCount, 1) : noteCount,
            RestDashCapacity(area, edge, noteCount, metrics));

    /// <summary>Marks to draw and notes left out when the folded strip has fewer places than there are notes: the last place says how many.</summary>
    public static (int Marks, int Hidden) RestOverflow(int noteCount, int places) =>
        noteCount <= places || places < 2 ? (Math.Min(noteCount, places), 0) : (places - 1, noteCount - places + 1);

    // --- Ventana ------------------------------------------------------------------------------

    /// <summary>
    /// Aire alrededor del contenido para que quepa su sombra. Con transparencia la ventana ya no se
    /// recorta con una región: la sombra se dibuja fuera de la pestaña y necesita sitio dentro de
    /// la ventana, o saldría cortada por el borde del HWND.
    /// </summary>
    public const double ShadowMargin = 18;

    /// <summary>Grosor de la ventana: la pestaña más el aire de su sombra.</summary>
    public const double WindowThickness = TabWidth + ShadowMargin;

    /// <summary>
    /// Ancho adaptativo del dock superior/inferior. Crece con la tira de reposo, como la longitud
    /// del dock lateral crece con sus pestañas, pero queda limitado para no ocupar toda la pantalla.
    /// </summary>
    public static double HorizontalWindowWidth(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null)
    {
        double thickness = (metrics ?? DockMetrics.Classic).WindowThickness;
        if (edge is not (EdgePosition.Top or EdgePosition.Bottom)) return thickness;

        if (metrics is { Row: true } row)
        {
            double content = RowViewportLength(area, noteCount, row) + row.TabGap + row.FooterWidthFor(5);
            return Math.Min(area.Width, Math.Max(content, row.RestStripLength(noteCount)) + ShadowMargin * 2);
        }

        double required = Math.Max(
            thickness,
            (metrics ?? DockMetrics.Classic).RestStripLength(noteCount) + (metrics ?? DockMetrics.Classic).RestContainerPad * 2);
        double fitBudget = Math.Max(thickness, area.Width - ShadowMargin * 2);
        double budget = Math.Max(thickness, Math.Min(area.Width * MaxScreenFraction, fitBudget));
        return Math.Min(required, budget);
    }

    /// <summary>Height of the single row of a <see cref="DockMetrics.Row"/> design: the pills and the buttons side by side.</summary>
    public const double RowThickness = 44;

    /// <summary>How much of a row of pills shows at once: whole pills only, leaving room for the buttons; the rest scrolls.</summary>
    public static double RowViewportLength(WorkingArea area, int noteCount, DockMetrics metrics)
    {
        double pitch = metrics.TabWidth + metrics.TabGap;
        double room = area.Width * MaxScreenFraction - metrics.FooterWidthFor(5) - metrics.TabGap - ShadowMargin * 2;
        int fit = Math.Max(1, (int)Math.Floor((room + metrics.TabGap) / pitch));
        return Math.Clamp(noteCount, 1, fit) * pitch - metrics.TabGap;
    }

    /// <summary>Longitud mínima, para que con 0-1 notas siga siendo un objetivo razonable.</summary>
    public const double MinContentLength = NaturalPitch;

    /// <summary>
    /// Alto de la fila de botones ("+" y engranaje), fuera de la lista con scroll para que siempre
    /// se puedan pulsar. Es el botón (32) más su margen (8), el relleno del panel
    /// oscuro que los agrupa (5 arriba y abajo) y aire para la sombra. Eran botones de 40 (78 en total): el pie pesaba tanto como una
    /// pestaña, y la acción importante (crear nota) ya se distingue por el color, no por el tamaño.
    /// </summary>
    public const double FooterLength = 60;

    /// <summary>Separación del borde físico de la pantalla.</summary>
    public const double EdgeMargin = 0;

    /// <summary>
    /// Aire por encima de la primera pestaña, **dentro** de la lista con scroll.
    ///
    /// La sombra de las pestañas se proyecta hacia arriba a propósito (ver <c>CardShadow</c> en
    /// EdgeDockWindow.xaml: así cada una sombrea a la de encima y el abanico se lee como un mazo
    /// escalonado). La primera no tiene ninguna encima, así que su sombra cae fuera del contenido —
    /// y el <c>ScrollViewer</c> recorta a su viewport, de modo que se perdía entera: la pestaña de
    /// arriba se veía como un rectángulo de canto recto, sin fundido, mientras las de abajo sí
    /// tenían su sombra. El hueco tiene que ir dentro del contenido desplazable (un margen en la
    /// lista), no como relleno del ScrollViewer, porque el recorte ocurre justo en ese borde.
    /// </summary>
    public const double TabShadowHeadroom = 14;

    /// <summary>
    /// Cuánto abanico se ve de una vez: el que hay, acotado al presupuesto. Lo que sobra existe y se
    /// alcanza con la rueda del ratón — el <c>ScrollViewer</c> del dock — en vez de estirar la
    /// ventana hasta salirse de la pantalla.
    /// </summary>
    public static double VisibleStripLength(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null) =>
        Math.Min(TabStripLength(area, edge, noteCount, metrics), FanBudget(area, edge, metrics));

    /// <summary>Longitud total de la ventana: el abanico visible + la fila de botones + aire de sombra.</summary>
    public static double WindowLength(WorkingArea area, EdgePosition edge, int noteCount, DockMetrics? metrics = null)
    {
        var m = metrics ?? DockMetrics.Classic;
        if (m.Row && edge is EdgePosition.Top or EdgePosition.Bottom) return RowThickness + ShadowMargin * 2;
        return Math.Max(VisibleStripLength(area, edge, noteCount, m), m.NaturalPitch)
            + m.TabShadowHeadroom + m.FooterLength + ShadowMargin * 2;
    }

    /// <summary>El rectángulo de la ventana, idéntico en reposo y desplegado. <paramref name="alignment"/>
    /// la coloca a lo largo de su borde: centrada (lo de siempre), al inicio o al final.</summary>
    public static Rect WindowRect(WorkingArea area, EdgePosition edge, int noteCount,
        DockAlignment alignment = DockAlignment.Center, DockMetrics? metrics = null)
    {
        var m = metrics ?? DockMetrics.Classic;
        double length = WindowLength(area, edge, noteCount, m);
        double width = HorizontalWindowWidth(area, edge, noteCount, m);

        // Posición de una ventana de `size` dentro de [origin, origin + available] según la alineación.
        static double Along(double origin, double available, double size, DockAlignment alignment) => alignment switch
        {
            DockAlignment.Start => origin + EdgeMargin,
            DockAlignment.End => origin + available - size - EdgeMargin,
            _ => origin + (available - size) / 2
        };

        return edge switch
        {
            EdgePosition.Top => new Rect(
                Along(area.X, area.Width, width, alignment), area.Y + EdgeMargin, width, length),
            EdgePosition.Bottom => new Rect(
                Along(area.X, area.Width, width, alignment), area.Y + area.Height - length - EdgeMargin, width, length),
            EdgePosition.Left => new Rect(
                area.X + EdgeMargin, Along(area.Y, area.Height, length, alignment), m.WindowThickness, length),
            EdgePosition.Right => new Rect(
                area.X + area.Width - m.WindowThickness - EdgeMargin, Along(area.Y, area.Height, length, alignment), m.WindowThickness, length),
            _ => throw new ArgumentOutOfRangeException(nameof(edge))
        };
    }

    /// <summary>Holgura extra alrededor de la tira de reposo en la zona sensible.</summary>
    public const double RestHitSlop = 12;

    /// <summary>
    /// La parte de <see cref="WindowRect"/> sensible al ratón con el dock en reposo: la tira de
    /// guiones, no la ventana entera. Con transparencia el resto de la ventana ya es transparente
    /// al clic, pero el sondeo de hover tampoco debe desplegar el dock por pasar el ratón sobre una
    /// zona vacía.
    ///
    /// La tira visible es muy fina (unos 12 px). Apuntar con esa precisión es incómodo y, sobre todo,
    /// al volver a abrir el dock con varias notas ya abiertas —que tapan el canto— el cursor casi
    /// nunca cae justo encima: si la zona no perdona algo, el primer sondeo lo da por fuera y pliega
    /// el dock nada más desplegarlo. Por eso la zona sensible se ensancha <see cref="RestHitSlop"/>
    /// px en cada dirección, sin salirse de la ventana: sigue sin cubrir el hueco transparente, pero
    /// perdona la puntería.
    /// </summary>
    public static Rect RestingVisibleRect(WorkingArea area, EdgePosition edge, int noteCount,
        DockAlignment alignment = DockAlignment.Center, DockMetrics? metrics = null)
    {
        var window = WindowRect(area, edge, noteCount, alignment, metrics);
        double windowLength = WindowLength(area, edge, noteCount, metrics);

        // Contra los guiones que se dibujan de verdad, no contra el número de notas: si hay más
        // notas de las que caben, la zona sensible tiene que coincidir con lo que se ve, o habría
        // una franja que responde al ratón sin nada debajo (o al revés).
        int dashes = VisibleRestDashes(area, edge, noteCount, metrics);
        double stripAxisLength = edge is EdgePosition.Top or EdgePosition.Bottom
            ? window.Width
            : windowLength;
        var m = metrics ?? DockMetrics.Classic;
        double sliver = m.RestSliverWidth;
        double length = Math.Min(m.RestStripLength(dashes) + m.RestContainerPad * 2, stripAxisLength);
        double start = Math.Max(0, (stripAxisLength - length) / 2);

        Rect tight = edge switch
        {
            EdgePosition.Top => new Rect(window.X + start, window.Y, length, sliver),
            EdgePosition.Bottom => new Rect(window.X + start, window.Y + window.Height - sliver, length, sliver),
            EdgePosition.Left => new Rect(window.X, window.Y + start, sliver, length),
            EdgePosition.Right => new Rect(window.X + window.Width - sliver, window.Y + start, sliver, length),
            _ => throw new ArgumentOutOfRangeException(nameof(edge))
        };

        // Ensanchar el objetivo, acotado a la ventana para no invadir el escritorio de alrededor.
        double slopX = Math.Min(RestHitSlop, Math.Max(0, tight.X - window.X));
        double slopRight = Math.Min(RestHitSlop, Math.Max(0, window.X + window.Width - (tight.X + tight.Width)));
        double slopY = Math.Min(RestHitSlop, Math.Max(0, tight.Y - window.Y));
        double slopBottom = Math.Min(RestHitSlop, Math.Max(0, window.Y + window.Height - (tight.Y + tight.Height)));

        return new Rect(
            tight.X - slopX,
            tight.Y - slopY,
            tight.Width + slopX + slopRight,
            tight.Height + slopY + slopBottom);
    }

}
