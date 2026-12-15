namespace Scribe.Server.Tests;

public sealed class SeaweedFSOptionsResolveTests
{
    private static SeaweedFSOptions Create(
        string? contentRoot = null,
        string? userDataRoot = null,
        string weedDir = "seaweed",
        string dataDir = "data",
        string registry = "process-registry.json") =>
        new()
        {
            ContentRootPath = contentRoot,
            UserDataRootPath = userDataRoot,
            Host = "localhost",
            MasterPort = 9333,
            VolumePort = 8080,
            FilerPort = 8888,
            WeedExecutableName = "weed.exe",
            WeedWorkingDirName = weedDir,
            DataDirName = dataDir,
            AssetsDirName = "assets",
            ProcessRegistryPath = registry,
            MaxVolumes = 8
        };

    [Fact]
    public void ResolveWeedWorkingDirectory_CombinesContentRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "scribe-weed-" + Guid.NewGuid().ToString("N"));
        var options = Create(contentRoot: root);
        Assert.Equal(Path.Combine(root, "seaweed"), options.ResolveWeedWorkingDirectory());
    }

    [Fact]
    public void ResolveWeedWorkingDirectory_KeepsAbsolutePath()
    {
        var absolute = Path.Combine(Path.GetTempPath(), "absolute-weed-" + Guid.NewGuid().ToString("N"));
        var options = Create(weedDir: absolute);
        Assert.Equal(absolute, options.ResolveWeedWorkingDirectory());
    }

    [Fact]
    public void ResolveDataDirectory_PrefersUserDataRoot()
    {
        var user = Path.Combine(Path.GetTempPath(), "scribe-ud-" + Guid.NewGuid().ToString("N"));
        var options = Create(contentRoot: "/content", userDataRoot: user);
        Assert.Equal(Path.Combine(user, "seaweed", "data"), options.ResolveDataDirectory());
    }

    [Fact]
    public void ResolveDataDirectory_FallsBackToWeedWorkingDir()
    {
        var root = Path.Combine(Path.GetTempPath(), "scribe-content-" + Guid.NewGuid().ToString("N"));
        var options = Create(contentRoot: root, userDataRoot: null);
        Assert.Equal(Path.Combine(root, "seaweed", "data"), options.ResolveDataDirectory());
    }

    [Fact]
    public void ResolveProcessRegistryPath_UsesUserDataWhenSet()
    {
        var user = Path.Combine(Path.GetTempPath(), "scribe-ud-" + Guid.NewGuid().ToString("N"));
        var options = Create(contentRoot: "/content", userDataRoot: user);
        Assert.Equal(
            Path.Combine(user, "seaweed", "process-registry.json"),
            options.ResolveProcessRegistryPath());
    }

    [Fact]
    public void ResolveProcessRegistryPath_KeepsAbsolute()
    {
        var absolute = Path.Combine(Path.GetTempPath(), "reg-" + Guid.NewGuid().ToString("N") + ".json");
        var options = Create(registry: absolute);
        Assert.Equal(absolute, options.ResolveProcessRegistryPath());
    }

    [Fact]
    public void FilerBaseUrl_IsHttpAuthority()
    {
        var options = Create();
        Assert.Equal("http://localhost:8888", options.FilerBaseUrl);
    }
}
