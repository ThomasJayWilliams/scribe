namespace Scribe.Server.Tests;

[Collection(AppUpdateTestCollection.Name)]
public sealed class AppUpdatePlatformTests
{
    [Fact]
    public void ResolveMsiAssetCandidates_PrefersArchSpecificNames()
    {
        var options = new UpdateOptions();
        var names = AppUpdatePlatform.ResolveMsiAssetCandidates(options);
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.EndsWith(".msi", n, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names[0], new[] { options.MsiAssetNameX64, options.MsiAssetNameArm64 });
    }

    [Fact]
    public void Sha256AssetName_AppendsExtension()
    {
        Assert.Equal("Scribe-win-x64.msi.sha256", AppUpdatePlatform.Sha256AssetName("Scribe-win-x64.msi"));
    }

#if DEBUG
    [Fact]
    public void IsSupported_WithoutOverride_IsFalseInDebug()
    {
        AppUpdatePlatform.IsSupportedOverride = null;
        Assert.False(AppUpdatePlatform.IsSupported);
    }
#endif
}
