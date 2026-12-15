using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Scribe.Server.Tests;

[Collection(AppUpdateTestCollection.Name)]
public sealed class AppUpdateServiceTests : IDisposable
{
    public AppUpdateServiceTests()
    {
        AppUpdatePlatform.IsSupportedOverride = () => true;
    }

    public void Dispose()
    {
        AppUpdatePlatform.IsSupportedOverride = null;
    }

    [Fact]
    public async Task CheckAsync_DisabledWhenPlatformUnsupported()
    {
        AppUpdatePlatform.IsSupportedOverride = () => false;
        var sut = CreateService(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var status = await sut.CheckAsync(CancellationToken.None);
        Assert.Equal("disabled", status.State);
        Assert.False(status.CanInstall);
    }

    [Fact]
    public async Task CheckAsync_ReportsAvailableWhenNewerMsiPresent()
    {
        var json = ReleaseJson(
            tag: "v9.9.9",
            assets:
            [
                ("Scribe-win-x64.msi", "https://example.test/Scribe-win-x64.msi"),
                ("Scribe-win-arm64.msi", "https://example.test/Scribe-win-arm64.msi")
            ]);
        var sut = CreateService(JsonHandler(json));
        var status = await sut.CheckAsync(CancellationToken.None);
        Assert.Equal("available", status.State);
        Assert.True(status.CanInstall);
        Assert.Equal("v9.9.9", status.LatestVersion);
        Assert.NotNull(status.MsiAssetName);
        Assert.EndsWith(".msi", status.MsiAssetName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CheckAsync_ReportsUpToDateWhenSameOrOlder()
    {
        var json = ReleaseJson(
            tag: AppVersion.Display,
            assets: [("Scribe-win-x64.msi", "https://example.test/Scribe-win-x64.msi")]);
        var sut = CreateService(JsonHandler(json));
        var status = await sut.CheckAsync(CancellationToken.None);
        Assert.Equal("upToDate", status.State);
        Assert.False(status.CanInstall);
    }

    [Fact]
    public async Task CheckAsync_ErrorsWhenMsiMissingForArch()
    {
        var json = ReleaseJson(tag: "v9.9.9", assets: [("notes.txt", "https://example.test/notes.txt")]);
        var sut = CreateService(JsonHandler(json));
        var status = await sut.CheckAsync(CancellationToken.None);
        Assert.Equal("error", status.State);
        Assert.Contains("missing an MSI", status.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApplyAsync_RejectsWhenHashAssetMissing()
    {
        var json = ReleaseJson(
            tag: "v9.9.9",
            assets: [("Scribe-win-x64.msi", "https://example.test/Scribe-win-x64.msi")]);
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("releases/latest", StringComparison.Ordinal))
            {
                return JsonResponse(json);
            }

            if (req.RequestUri.AbsolutePath.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(Encoding.UTF8.GetBytes("msi-bytes"))
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = CreateService(handler);
        var result = await sut.ApplyAsync(CancellationToken.None);
        Assert.False(result.Accepted);
        Assert.Contains("sha256", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApplyAsync_RejectsHashMismatch()
    {
        var msiName = AppUpdatePlatform.ResolveMsiAssetCandidates(new UpdateOptions())[0];
        var shaName = AppUpdatePlatform.Sha256AssetName(msiName);
        var json = ReleaseJson(
            tag: "v9.9.9",
            assets:
            [
                (msiName, "https://example.test/" + msiName),
                (shaName, "https://example.test/" + shaName)
            ]);

        var handler = new FakeHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.Contains("releases/latest", StringComparison.Ordinal))
            {
                return JsonResponse(json);
            }

            if (path.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  " + msiName)
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("msi-bytes"))
            };
        });

        var sut = CreateService(handler);
        var result = await sut.ApplyAsync(CancellationToken.None);
        Assert.False(result.Accepted);
        Assert.Contains("SHA-256", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("# comment\ndeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef  file.msi\n")]
    [InlineData("DEADBEEFDEADBEEFDEADBEEFDEADBEEFDEADBEEFDEADBEEFDEADBEEFDEADBEEF")]
    public void ParseSha256File_AcceptsCommonFormats(string contents)
    {
        var hash = AppUpdateService.ParseSha256File(contents);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash.ToLowerInvariant(), hash);
    }

    [Fact]
    public void ParseSha256File_ThrowsWhenMissing()
    {
        Assert.Throws<InvalidOperationException>(() => AppUpdateService.ParseSha256File("not-a-hash"));
    }

    private static AppUpdateService CreateService(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.github.com/") };
        return new AppUpdateService(
            http,
            Options.Create(new UpdateOptions()),
            new FakeLifetime(),
            new FakeEnv(),
            NullLogger<AppUpdateService>.Instance);
    }

    private static FakeHandler JsonHandler(string json) =>
        new(_ => JsonResponse(json));

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static string ReleaseJson(string tag, (string Name, string Url)[] assets)
    {
        var assetJson = string.Join(",", assets.Select(a =>
            $"{{\"name\":\"{a.Name}\",\"browser_download_url\":\"{a.Url}\"}}"));
        return $"{{\"tag_name\":\"{tag}\",\"name\":\"{tag}\",\"html_url\":\"https://example.test/{tag}\",\"assets\":[{assetJson}]}}";
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public void StopApplication() { }
    }

    private sealed class FakeEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
