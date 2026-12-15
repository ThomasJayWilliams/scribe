namespace Scribe.Server.Tests;

public sealed class AppVersionComparerTests
{
    [Theory]
    [InlineData("v1.2.3", 1, 2, 3)]
    [InlineData("1.0.0", 1, 0, 0)]
    [InlineData("v2.1.0-beta", 2, 1, 0)]
    public void TryParse_AcceptsReleaseTags(string raw, int major, int minor, int build)
    {
        Assert.True(AppVersionComparer.TryParse(raw, out var version));
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(build, version.Build);
    }

    [Fact]
    public void Compare_OrdersVersions()
    {
        Assert.True(AppVersionComparer.TryParse("v1.0.0", out var older));
        Assert.True(AppVersionComparer.TryParse("v1.1.0", out var newer));
        Assert.True(AppVersionComparer.Compare(older, newer) < 0);
        Assert.Equal(0, AppVersionComparer.Compare(newer, newer));
    }

    [Theory]
    [InlineData("abc123def456abc123def456abc123def456abc123def456abc123def456abcd  Scribe.msi")]
    [InlineData("ABC123DEF456ABC123DEF456ABC123DEF456ABC123DEF456ABC123DEF456ABCD")]
    public void ParseSha256File_ReadsDigest(string contents)
    {
        var hash = AppUpdateService.ParseSha256File(contents);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, hash.ToLowerInvariant());
    }
}
