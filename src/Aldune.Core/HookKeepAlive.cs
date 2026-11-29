namespace Aldune.Core;

/// <summary>
/// Keeps the managed callback of a Win32 hook reachable from the moment the hook is installed until Windows confirms it was removed.
/// A low-level hook outlives the window that installed it if anything skips its uninstall; the runtime then aborts the whole app
/// (FailFast, "callback on a garbage collected delegate") the next time any hook of the chain calls into the collected thunk.
/// Thread-safe: hooks are installed and removed from the UI thread, but the registry is static.
/// </summary>
public static class HookKeepAlive
{
    private static readonly object Gate = new();
    private static readonly Dictionary<nint, Delegate> Live = new();

    /// <summary>How many hooks are currently kept alive (for diagnostics and tests).</summary>
    public static int Count { get { lock (Gate) return Live.Count; } }

    /// <summary>Roots <paramref name="callback"/> under <paramref name="hook"/>. A zero handle (failed install) is ignored.</summary>
    public static void Add(nint hook, Delegate callback)
    {
        if (hook == 0) return;
        lock (Gate) Live[hook] = callback;
    }

    /// <summary>Releases the callback of <paramref name="hook"/>; unknown or zero handles do nothing.</summary>
    public static void Remove(nint hook)
    {
        if (hook == 0) return;
        lock (Gate) Live.Remove(hook);
    }
}
