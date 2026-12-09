using Aldune.Core;

namespace Aldune.Core.Tests;

public class InstalledCopyTests
{
    [Theory]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Aldune\", @"C:\Users\a\AppData\Local\Programs\Aldune\aldune.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Aldune", @"c:\users\A\appdata\local\programs\aldune\aldune.exe", true)]
    [InlineData(@"D:\Apps\Aldune", @"D:\Apps\Aldune\aldune.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Aldune", @"C:\Portable\aldune.exe", false)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Aldune", @"C:\Users\a\AppData\Local\Programs\Aldune\sub\aldune.exe", false)]
    [InlineData(@"C:\Users\a\AppData\Local\Programs\Aldune", @"C:\Users\a\AppData\Local\Programs\Aldune\..\Other\aldune.exe", false)]
    [InlineData(null, @"C:\Portable\aldune.exe", false)]
    [InlineData("", @"C:\Portable\aldune.exe", false)]
    [InlineData(@"C:\Apps\Aldune", null, false)]
    [InlineData(@"relative\path", @"relative\path\aldune.exe", false)]
    public void IsInstalledCopy_MatchesOnlyTheInstallFolderOfTheSetup(string? installLocation, string? exePath, bool expected)
    {
        Assert.Equal(expected, InstalledCopy.IsInstalledCopy(installLocation, exePath));
    }
}
