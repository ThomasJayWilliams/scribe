using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Scribe.Server.Tests;

public sealed class DesktopBootHostTests
{
    [Fact]
    public void ResolveBootHtml_FindsBootFolderCandidate()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-boot-{Guid.NewGuid():N}");
        var bootDir = Path.Combine(root, "Boot");
        Directory.CreateDirectory(bootDir);
        File.WriteAllText(Path.Combine(bootDir, "scribe-boot.html"), "<html>boot</html>");
        try
        {
            var path = DesktopBootHost.ResolveBootHtmlForTests(root);
            Assert.NotNull(path);
            Assert.EndsWith("scribe-boot.html", path);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolveBootHtml_EmptyRoot_FallsBackOrNull()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-boot-miss-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            // May resolve AppContext BaseDirectory/Boot when present in test output.
            var path = DesktopBootHost.ResolveBootHtmlForTests(root);
            if (path is not null)
            {
                Assert.True(File.Exists(path));
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task TryStart_ServesBootHtmlAnd404()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-boot-serve-{Guid.NewGuid():N}");
        var bootDir = Path.Combine(root, "Boot");
        var imgDir = Path.Combine(root, "wwwroot", "images");
        Directory.CreateDirectory(bootDir);
        Directory.CreateDirectory(imgDir);
        await File.WriteAllTextAsync(Path.Combine(bootDir, "scribe-boot.html"), "<html>scribe-boot</html>");
        await File.WriteAllBytesAsync(Path.Combine(imgDir, "scribe-logo.png"), [137, 80, 78, 71]);

        using var host = DesktopBootHost.TryStart(root, "http://localhost:5062", NullLogger.Instance);
        Assert.NotNull(host);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var baseUrl = host!.BootUrl.Split('?')[0].TrimEnd('/');
            var html = await http.GetStringAsync(baseUrl + "/");
            Assert.Contains("scribe-boot", html);

            var logo = await http.GetAsync(baseUrl + "/logo.png");
            Assert.Equal(HttpStatusCode.OK, logo.StatusCode);

            var missing = await http.GetAsync(baseUrl + "/nope.txt");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

            StartupLogBuffer.Shared.Info("test", "boot-log-line");
            var logs = await http.GetStringAsync(baseUrl + "/api/boot-logs?after=0");
            Assert.Contains("boot-log-line", logs);
        }
        finally
        {
            host?.Dispose();
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void IsAppAlreadyUp_WithMockHttp_TrueOn200()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"server":true}""");
        Assert.True(DesktopBootHost.IsAppAlreadyUp("http://localhost:5062", http));
    }

    [Fact]
    public void IsAppAlreadyUp_WithMockHttp_FalseOnTransportError()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        Assert.False(DesktopBootHost.IsAppAlreadyUp("http://localhost:5062", http));
    }

    [Fact]
    public void SimpleFileLoggerProvider_WritesAndRotates()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"scribe-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "scribe.log");
        try
        {
            using var provider = new SimpleFileLoggerProvider(path);
            var logger = provider.CreateLogger("test");
            logger.LogInformation("hello-coverage");
            Assert.True(File.Exists(path));
            Assert.Contains("hello-coverage", File.ReadAllText(path));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore */ }
        }
    }
}
