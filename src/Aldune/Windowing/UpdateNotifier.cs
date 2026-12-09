using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Aldune.Core;
using Aldune.Interop;
using Aldune.Resources;

namespace Aldune.Windowing;

/// <summary>Un único sondeo por app, independiente de los globos de recordatorio de notas.</summary>
internal sealed class UpdateNotifier : IDisposable
{
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly Func<string, CancellationToken, Task<ReleaseUpdate?>> _check;
    private readonly Action<Uri> _open;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly HashSet<Version> _notified = new();
    private readonly ToastCenter _toasts;
    private ToastWindow? _toast;
    private bool _checking;
    private readonly Func<bool> _automaticChecksEnabled;
    private bool _manualRequested;
    private bool _disposed;
    private bool _availableShown;
    private bool _installing;
    private bool _cleaned;
    private readonly Func<bool> _canInstall;
    private readonly Func<ReleaseUpdate, IProgress<double>, CancellationToken, Task> _install;

    /// <summary>Cada cuánto se vuelve a mirar mientras el aviso de una versión nueva sigue sin responder.</summary>
    internal static readonly TimeSpan PendingRecheck = TimeSpan.FromHours(1);

    /// <param name="check">Solo para pruebas: sustituye a la consulta a GitHub.</param>
    /// <param name="open">Solo para pruebas: sustituye a abrir el navegador.</param>
    /// <param name="canInstall">Solo para pruebas: si esta copia se actualiza sola (por defecto, solo la instalada).</param>
    /// <param name="install">Solo para pruebas: sustituye a descargar y ejecutar el instalador.</param>
    internal UpdateNotifier(ToastCenter toasts, Func<bool> automaticChecksEnabled,
        Func<string, CancellationToken, Task<ReleaseUpdate?>>? check = null, Action<Uri>? open = null,
        Func<bool>? canInstall = null, Func<ReleaseUpdate, IProgress<double>, CancellationToken, Task>? install = null)
    {
        _toasts = toasts;
        _automaticChecksEnabled = automaticChecksEnabled;
        _check = check ?? ((version, token) => new ReleaseUpdateChecker(_client,
            UpdateInstaller.LatestReleaseApiOverride() ?? ReleaseUpdateChecker.LatestReleaseApi).CheckAsync(version, token));
        _open = open ?? (uri => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }));
        _canInstall = canInstall ?? UpdateInstaller.CanUpdateInPlace;
        _install = install ?? ((update, progress, token) => UpdateInstaller.RunAsync(update, progress, token, () => AnnounceRestartAsync(update)));
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        // Las carpetas de actualizaciones anteriores (el instalador en marcha no podía borrar la suya).
        if (!_cleaned) { _cleaned = true; _ = Task.Run(UpdateInstaller.CleanLeftovers); }
        _timer.Interval = TimeSpan.FromHours(24);
        // Se consulta en cada vuelta y no al construir: apagarlo en Ajustes vale sin reiniciar.
        if (!_automaticChecksEnabled()) return;
        await CheckAsync(manual: false);
        // Con un aviso sin responder, otra versión que salga mientras tanto tiene que reemplazarlo pronto, no a las 24 h.
        if (_availableShown && !_disposed) _timer.Interval = PendingRecheck;
    }

    internal void CheckManually() => _ = CheckAsync(manual: true);

    private async Task CheckAsync(bool manual)
    {
        if (_disposed || _installing) return;
        if (manual)
        {
            _manualRequested = true;
            ShowMessage(new ToastContent(Strings.UpdateWindowTitle, Strings.UpdateChecking));
        }
        if (_checking) return;
        _checking = true;
        try
        {
            var update = await _check(AppInfo.Version, _shutdown.Token);
            if (_disposed) return;
            if (update is not null)
            {
                var firstNotice = _notified.Add(update.Version);
                if (firstNotice || _manualRequested)
                    ShowAvailable(update);
            }
            else if (_manualRequested)
            {
                ShowMessage(new ToastContent(Strings.UpdateWindowTitle, Strings.UpdateCurrentMessage,
                    AutoDismiss: TimeSpan.FromSeconds(6)));
            }
        }
        catch (OperationCanceledException) when (_disposed)
        {
            // Salir no es un error y nunca debe crear otra ventana.
        }
        catch (Exception)
        {
            // Red caída, límite de GitHub o JSON inválido: en automático se reintenta mañana.
            if (!_disposed && _manualRequested)
                ShowMessage(new ToastContent(Strings.UpdateWindowTitle, Strings.UpdateErrorMessage,
                    AutoDismiss: TimeSpan.FromSeconds(10)));
        }
        finally
        {
            _checking = false;
            _manualRequested = false;
        }
    }

    /// <summary>
    /// "Hay una versión nueva": se queda hasta que se responde. En una copia instalada, «Actualizar» descarga,
    /// comprueba contra el manifiesto firmado y ejecuta el instalador; en cualquier otra (portable, desarrollo)
    /// «Descargar» solo abre la página de la versión.
    /// </summary>
    private void ShowAvailable(ReleaseUpdate update)
    {
        var version = update.Version.ToString(update.Version.Revision == 0 ? 3 : 4);
        ToastContent content = null!;
        var primary = _canInstall()
            ? new ToastAction(Strings.UpdateInstall, () => _ = InstallAsync(update), Primary: true, Closes: false)
            : new ToastAction(Strings.UpdateDownload, () => _ = OpenLatestAsync(update.DownloadUri, content),
                Primary: true, Closes: false);
        content = new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateAvailableMessage(version),
            [new ToastAction(Strings.UpdateLater, () => { }), primary]);
        _availableShown = true;
        ShowMessage(content);
    }

    /// <summary>
    /// «Actualizar»: el mismo aviso pasa a «Descargando… n %» y luego a «Instalando…» (el instalador cierra Aldune y abre la
    /// nueva). Si algo falla no se instala nada: el aviso lo cuenta y ofrece la página, como antes.
    /// </summary>
    private async Task InstallAsync(ReleaseUpdate update)
    {
        if (_installing || _disposed) return;
        _installing = true;
        var lastPercent = -1;
        var progress = new Progress<double>(fraction =>
        {
            var percent = (int)Math.Clamp(fraction * 100, 0, 100);
            if (percent == lastPercent || _disposed) return;
            lastPercent = percent;
            ShowMessage(new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateDownloadingMessage(percent)));
        });
        try
        {
            ShowMessage(new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateDownloadingMessage(0)));
            await _install(update, progress, _shutdown.Token);
            if (!_disposed) ShowMessage(new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateRestartingMessage(update.Version.ToString(3))));
        }
        catch (OperationCanceledException) when (_disposed)
        {
            // Salir no es un error.
        }
        catch (Exception)
        {
            _installing = false;
            if (_disposed) return;
            ToastContent content = null!;
            content = new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateInstallFailedMessage,
            [
                new ToastAction(Strings.UpdateLater, () => { }),
                new ToastAction(Strings.UpdateOpenPage, () => _ = OpenLatestAsync(update.DownloadUri, content),
                    Primary: true, Closes: false),
            ]);
            ShowMessage(content);
        }
    }

    /// <summary>
    /// The download is checked and the setup is about to start: it closes Aldune within a second and the new one opens by itself a few
    /// seconds later, so say so now, and give the toast a moment to be drawn before the window goes away.
    /// </summary>
    private async Task AnnounceRestartAsync(ReleaseUpdate update)
    {
        if (_disposed) return;
        ShowMessage(new ToastContent(Strings.UpdateAvailableTitle, Strings.UpdateRestartingMessage(update.Version.ToString(3))));
        await Task.Delay(TimeSpan.FromMilliseconds(1500));
    }

    /// <summary>
    /// «Descargar»: antes de abrir la página se vuelve a mirar cuál es la última versión (con poco margen), porque puede
    /// haber salido otra desde que se enseñó el aviso; sin red o con error se abre la que enseñaba.
    /// </summary>
    private async Task OpenLatestAsync(Uri shown, ToastContent content)
    {
        var target = shown;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            if (await _check(AppInfo.Version, limit.Token) is { } latest)
            {
                _notified.Add(latest.Version);
                target = latest.DownloadUri;
            }
        }
        catch (Exception)
        {
            // Sin red o GitHub no responde: vale la página que enseñaba el aviso.
        }
        if (_disposed) return;
        try
        {
            _open(target);
            _toast?.Close();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // El error se cuenta en el mismo aviso, con los botones intactos para reintentar.
            _toast?.SetContent(content with { Message = Strings.UpdateOpenErrorMessage });
        }
    }

    /// <summary>
    /// Un único aviso de actualizaciones a la vez: "Buscando…" se convierte en el resultado en el
    /// mismo sitio, en vez de apilar uno nuevo.
    /// </summary>
    private void ShowMessage(ToastContent content)
    {
        if (_toast is null)
        {
            var toast = _toasts.Show(content);
            _toast = toast;
            toast.Closed += (_, _) => { if (_toast == toast) { _toast = null; _availableShown = false; } };
        }
        else
        {
            _toast.SetContent(content);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
        _shutdown.Cancel();
        _client.Dispose();
        _shutdown.Dispose();
        _toast?.Close();
        _toast = null;
    }
}
