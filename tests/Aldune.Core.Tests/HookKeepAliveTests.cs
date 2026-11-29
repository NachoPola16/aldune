using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

[Collection("HookKeepAlive")]
public class HookKeepAliveTests
{
    [Fact]
    public void AddThenRemove_TracksTheHandle()
    {
        int before = HookKeepAlive.Count;
        HookKeepAlive.Add(1001, new Action(() => { }));
        Assert.Equal(before + 1, HookKeepAlive.Count);
        HookKeepAlive.Remove(1001);
        Assert.Equal(before, HookKeepAlive.Count);
    }

    [Fact]
    public void ZeroAndUnknownHandles_AreIgnored()
    {
        int before = HookKeepAlive.Count;
        HookKeepAlive.Add(0, new Action(() => { }));
        HookKeepAlive.Remove(0);
        HookKeepAlive.Remove(987654);
        Assert.Equal(before, HookKeepAlive.Count);
    }

    [Fact]
    public void ARegisteredCallback_SurvivesGarbageCollection_UntilRemoved()
    {
        var weak = Register(2002);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.True(weak.IsAlive);

        HookKeepAlive.Remove(2002);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(weak.IsAlive);
    }

    // Separate method so no local keeps the delegate alive in the caller.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference Register(nint hook)
    {
        // Captures a local so the compiler cannot cache the delegate in a static field.
        int captured = Environment.TickCount;
        var callback = new Func<int>(() => captured);
        HookKeepAlive.Add(hook, callback);
        return new WeakReference(callback);
    }
}
