namespace Aldune.Core;

/// <summary>
/// Reads the value Windows keeps under <c>HKCU\...\Explorer\StartupApproved\Run</c> for a startup entry. Task Manager's Startup tab
/// does not delete the <c>Run</c> value when the person switches an app off: it writes this flag (first byte odd = disabled, even = enabled;
/// no value = enabled). Settings must honour it, otherwise it shows «Open at sign-in» ticked while Windows does not start the app.
/// </summary>
public static class StartupApproval
{
    public static bool IsDisabled(byte[]? approvedValue) => approvedValue is { Length: > 0 } && (approvedValue[0] & 1) == 1;
}
