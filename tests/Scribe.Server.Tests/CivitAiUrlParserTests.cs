using Scribe.Server;

namespace Scribe.Server.Tests;

public class CivitAiUrlParserTests
{
    [Theory]
    [InlineData("https://civitai.com/models/12345", "civitai.com", false, 12345L, null)]
    [InlineData("https://www.civitai.com/models/99/some-slug", "civitai.com", false, 99L, null)]
    [InlineData("https://civitai.red/models/7?modelVersionId=88", "civitai.red", true, 7L, 88L)]
    [InlineData("https://civitai.com/model-versions/555", "civitai.com", false, null, 555L)]
    public void ParseOrThrow_AcceptsModelAndVersionUrls(
        string url,
        string host,
        bool isRed,
        long? modelId,
        long? versionId)
    {
        var parsed = CivitAiUrlParser.ParseOrThrow(url);
        Assert.Equal(host, parsed.Host);
        Assert.Equal(isRed, parsed.IsRedHost);
        Assert.Equal(modelId, parsed.ModelId);
        Assert.Equal(versionId, parsed.VersionId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("https://example.com/models/1")]
    [InlineData("https://civitai.com/")]
    [InlineData("https://civitai.com/user/foo")]
    public void ParseOrThrow_RejectsInvalidUrls(string url)
    {
        var ex = Assert.Throws<ServerException>(() => CivitAiUrlParser.ParseOrThrow(url));
        Assert.Equal(ErrorCode.CivitAiUrlInvalid, ex.Code);
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public void BuildUrls_UsePublicHost()
    {
        Assert.Equal("https://civitai.com/models/10", CivitAiUrlParser.BuildModelPageUrl(10));
        Assert.Equal(
            "https://civitai.com/models/10?modelVersionId=20",
            CivitAiUrlParser.BuildVersionPageUrl(10, 20));
    }
}
