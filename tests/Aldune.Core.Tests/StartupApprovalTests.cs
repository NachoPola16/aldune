using Aldune.Core;

namespace Aldune.Core.Tests;

public class StartupApprovalTests
{
    [Fact]
    public void NoValueMeansEnabled()
    {
        // Windows writes nothing under StartupApproved\Run until the person flips the switch in Task Manager.
        Assert.False(StartupApproval.IsDisabled(null));
    }

    [Theory]
    [InlineData(0x02)]
    [InlineData(0x06)]
    public void EvenFirstByteMeansEnabled(byte first)
    {
        Assert.False(StartupApproval.IsDisabled(new byte[] { first, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }));
    }

    [Theory]
    [InlineData(0x03)]
    [InlineData(0x07)]
    public void OddFirstByteMeansDisabledInTaskManager(byte first)
    {
        Assert.True(StartupApproval.IsDisabled(new byte[] { first, 0, 0, 0, 0xAA, 0xBB, 0xCC, 0xDD, 0, 0, 0, 0 }));
    }

    [Fact]
    public void AnEmptyOrUnexpectedValueNeverDisables()
    {
        // Anything we cannot read as «disabled» is treated as enabled: the Run value is the source of truth and the flag only vetoes it.
        Assert.False(StartupApproval.IsDisabled(Array.Empty<byte>()));
    }
}
