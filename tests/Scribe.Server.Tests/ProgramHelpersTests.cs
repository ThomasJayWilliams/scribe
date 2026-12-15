namespace Scribe.Server.Tests;

public sealed class ProgramHelpersTests
{
    [Fact]
    public void ShouldOpenBrowser_NoBrowserFlag_False()
        => Assert.False(Program.ShouldOpenBrowser(["--no-browser"]));

    [Fact]
    public void ShouldOpenBrowser_OpenBrowserFlag_True()
        => Assert.True(Program.ShouldOpenBrowser(["--open-browser"]));

    [Fact]
    public void ShouldOpenBrowser_DesktopFlag_True()
        => Assert.True(Program.ShouldOpenBrowser(["--desktop"]));

    [Fact]
    public void ShouldOpenBrowser_Default_FollowsIsDesktopHost()
        => Assert.Equal(Program.IsDesktopHost(), Program.ShouldOpenBrowser([]));

    [Fact]
    public void IsDesktopHost_OnLinuxDebug_IsFalse()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.False(Program.IsDesktopHost());
        }
    }

    [Fact]
    public void ResolvePublishedContentRoot_ReturnsExistingDirectory()
    {
        var root = Program.ResolvePublishedContentRoot();
        Assert.True(Directory.Exists(root));
    }
}
