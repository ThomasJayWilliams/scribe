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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolvePublishedContentRoot_MissingBaseDir_FallsBackToCurrentDirectory(string? baseDir)
    {
        var root = Program.ResolvePublishedContentRoot(baseDir);
        Assert.Equal(ProcessDirectory.GetCurrentOrBase(), root);
    }

    [Fact]
    public void ResolvePublishedContentRoot_MissingDirectory_FallsBackToCurrentDirectory()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"scribe-missing-{Guid.NewGuid():N}");
        var root = Program.ResolvePublishedContentRoot(missing);
        Assert.Equal(ProcessDirectory.GetCurrentOrBase(), root);
    }

    [Fact]
    public void HandleSecondInstance_CreatedNew_DoesNotOpen()
    {
        string? opened = null;
        var handled = Program.HandleSecondInstance(
            createdNew: true,
            openBrowser: true,
            appUrl: "http://127.0.0.1:5177/",
            isAppAlreadyUp: _ => true,
            openBrowserAction: url => opened = url);
        Assert.False(handled);
        Assert.Null(opened);
    }

    [Fact]
    public void HandleSecondInstance_Existing_OpensAppWhenUp()
    {
        string? opened = null;
        var handled = Program.HandleSecondInstance(
            createdNew: false,
            openBrowser: true,
            appUrl: "http://127.0.0.1:5177/",
            isAppAlreadyUp: _ => true,
            openBrowserAction: url => opened = url);
        Assert.True(handled);
        Assert.Equal("http://127.0.0.1:5177/", opened);
    }

    [Fact]
    public void HandleSecondInstance_Existing_OpensBootWhenDown()
    {
        string? opened = null;
        var handled = Program.HandleSecondInstance(
            createdNew: false,
            openBrowser: true,
            appUrl: "http://127.0.0.1:5177/",
            isAppAlreadyUp: _ => false,
            openBrowserAction: url => opened = url);
        Assert.True(handled);
        Assert.Contains($"{DesktopBootHost.BootPort}", opened);
        Assert.Contains("app=", opened);
    }

    [Fact]
    public void HandleSecondInstance_Existing_NoBrowserOnNonWindows_SkipsOpen()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string? opened = null;
        var handled = Program.HandleSecondInstance(
            createdNew: false,
            openBrowser: false,
            appUrl: "http://127.0.0.1:5177/",
            isAppAlreadyUp: _ => true,
            openBrowserAction: url => opened = url);
        Assert.True(handled);
        Assert.Null(opened);
    }

    [Fact]
    public void ResolveSecondInstanceUrl_UsesBootWhenDown()
    {
        var url = Program.ResolveSecondInstanceUrl(
            "http://127.0.0.1:5177/",
            _ => false);
        Assert.StartsWith($"http://127.0.0.1:{DesktopBootHost.BootPort}/", url);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void ShouldOpenAppAfterKestrelStart_Matches(bool openBrowser, bool bootStarted, bool expected)
        => Assert.Equal(expected, Program.ShouldOpenAppAfterKestrelStart(openBrowser, bootStarted));

    [Fact]
    public void ResolveDesktopLogDirectory_UnderLocalAppDataOrContentRoot()
    {
        var dir = Program.ResolveDesktopLogDirectory("/tmp/scribe-content");
        Assert.False(string.IsNullOrWhiteSpace(dir));
        Assert.Contains("logs", dir, StringComparison.OrdinalIgnoreCase);
    }
}
