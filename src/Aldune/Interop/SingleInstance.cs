using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using Aldune.Core;

namespace Aldune.Interop;

/// <summary>
/// Una sola Aldune por sesión de Windows (el mutex sin prefijo vive en la sesión: con el mismo usuario
/// en dos sesiones de escritorio remoto habría dos). Sin esto, arrancar con Windows y luego abrirla desde el
/// acceso directo dejaba dos instancias: dos docks, el atajo global registrado dos veces y dos
/// autoguardados escribiendo sobre las mismas notas.
///
/// La segunda instancia no se queda callada: avisa a la primera con un evento con nombre, y la
/// primera responde abriendo el gestor de notas, para que quien la abrió vea que ya estaba en marcha.
/// El instalador mira el mutex para saber si Aldune está abierta y, si lo está, le pide que se cierre
/// con otro evento con nombre (ver <see cref="ListenForQuit"/>).
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly EventWaitHandle _quit;
    private readonly CancellationTokenSource _stopLinks = new();
    private const int MaxJoinLinkBytes = 8192;
    private static readonly string JoinPipeName = GetJoinPipeName();
    private RegisteredWaitHandle? _registration;
    private RegisteredWaitHandle? _quitRegistration;

    private SingleInstance(Mutex mutex, EventWaitHandle activate)
    {
        _mutex = mutex;
        _activate = activate;
        _quit = new EventWaitHandle(false, EventResetMode.AutoReset, BrandIdentity.SingleInstanceQuitEventName);
    }

    /// <summary>La instancia, si es la primera; null si ya había otra (a la que se ha avisado).</summary>
    internal static SingleInstance? TryAcquire(string? joinLink = null)
    {
        var mutex = new Mutex(initiallyOwned: false, BrandIdentity.SingleInstanceMutexName);
        bool owned;
        try
        {
            owned = mutex.WaitOne(TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            // La instancia anterior se cerró de golpe sin soltarlo: el mutex pasa a ser nuestro.
            owned = true;
        }

        var activate = new EventWaitHandle(false, EventResetMode.AutoReset, BrandIdentity.SingleInstanceActivateEventName);
        if (owned) return new SingleInstance(mutex, activate);

        // Deja que la primera se ponga delante: sin permiso, Windows no le deja traer el gestor al
        // frente desde segundo plano y se quedaba parpadeando en la barra de tareas.
        AllowSetForegroundWindow(AnyProcess);
        if (joinLink is null || !TryForwardJoinLink(joinLink)) activate.Set();
        activate.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>Llama a <paramref name="onActivate"/> (en un hilo del pool) cada vez que otra
    /// instancia intenta arrancar.</summary>
    internal void ListenForActivation(Action onActivate)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _activate, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Llama a <paramref name="onQuit"/> (en un hilo del pool) cuando el instalador pide que
    /// Aldune se cierre para actualizarla o desinstalarla. Antes, con <c>AppMutex</c>, el instalador se
    /// paraba hasta que se cerrara a mano, y su ventana quedaba debajo de las notas y el dock, que
    /// están siempre encima.</summary>
    internal void ListenForQuit(Action onQuit)
    {
        _quitRegistration = ThreadPool.RegisterWaitForSingleObject(
            _quit, (_, _) => onQuit(), null, Timeout.Infinite, executeOnlyOnce: true);
    }

    private static string GetJoinPipeName()
    {
        using var process = Process.GetCurrentProcess();
        return BrandIdentity.SingleInstanceMutexName + ".Join." + process.SessionId;
    }

    private static bool TryForwardJoinLink(string link)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", JoinPipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(3000);
            pipe.Write(Encoding.UTF8.GetBytes(link));
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal void ListenForJoinLinks(Action<string> onLink)
    {
        var stopping = _stopLinks.Token;
        _ = Task.Run(async () =>
        {
            while (!stopping.IsCancellationRequested)
            {
                try
                {
                    using var pipe = new NamedPipeServerStream(JoinPipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(stopping);
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                    deadline.CancelAfter(TimeSpan.FromSeconds(3));
                    var buffer = new byte[MaxJoinLinkBytes + 1];
                    var length = await pipe.ReadAtLeastAsync(buffer, buffer.Length, false, deadline.Token);
                    if (length > MaxJoinLinkBytes) continue;
                    var link = Encoding.UTF8.GetString(buffer, 0, length);
                    if (JoinLink.Find(link) is not null) onLink(link);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or UnauthorizedAccessException)
                {
                    if (!stopping.IsCancellationRequested)
                        await Task.Delay(TimeSpan.FromMilliseconds(100));
                }
            }
        });
    }

    private const int AnyProcess = -1;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    public void Dispose()
    {
        _stopLinks.Cancel();
        _stopLinks.Dispose();
        _registration?.Unregister(null);
        _quitRegistration?.Unregister(null);
        _activate.Dispose();
        _quit.Dispose();
        try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
        _mutex.Dispose();
    }
}
