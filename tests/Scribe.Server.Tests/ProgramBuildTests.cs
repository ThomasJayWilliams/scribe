using Microsoft.Extensions.DependencyInjection;

namespace Scribe.Server.Tests;

/// <summary>
/// Builds the real <see cref="Program.BuildWebApplication"/> host without <c>Run()</c>.
/// Isolates user data via LOCALAPPDATA; skips SPA packaging.
/// </summary>
public sealed class ProgramBuildTests
{
    [Fact]
    public async Task BuildWebApplication_RegistersCoreServices()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"scribe-build-{Guid.NewGuid():N}");
        var localAppData = Path.Combine(Path.GetTempPath(), $"scribe-lda-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(Path.Combine(contentRoot, "wwwroot"));
        Directory.CreateDirectory(localAppData);

        File.WriteAllText(
            Path.Combine(contentRoot, "appsettings.json"),
            """
            {
              "Urls": "http://127.0.0.1:0",
              "Exiftool": {
                "ExecutableRelativePath": "tools/fake-exiftool.sh"
              },
              "Seaweed": {
                "Host": "127.0.0.1",
                "MasterPort": 9333,
                "VolumePort": 8080,
                "FilerPort": 8888,
                "WeedWorkingDirName": "seaweed",
                "WeedExecutableName": "weed",
                "DataDirName": "data",
                "AssetsDirName": "assets",
                "ProcessRegistryPath": "process-registry.json"
              },
              "ComfyCloud": { "BaseUrl": "https://cloud.comfy.org" }
            }
            """);
        // Satisfy ExiftoolWrapper ctor File.Exists check (not executed in this test).
        Directory.CreateDirectory(Path.Combine(contentRoot, "tools"));
        File.WriteAllText(Path.Combine(contentRoot, "tools", "fake-exiftool.sh"), "#!/bin/sh\n");

        var prevLocal = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        var prevEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var prevCwd = Directory.GetCurrentDirectory();
        string? opened = null;
        var endpointsSrc = Path.Combine(AppContext.BaseDirectory, "Scribe.Server.staticwebassets.endpoints.json");
        var endpointsDest = Path.Combine(AppContext.BaseDirectory, "testhost.staticwebassets.endpoints.json");
        try
        {
            if (File.Exists(endpointsSrc))
            {
                File.Copy(endpointsSrc, endpointsDest, overwrite: true);
            }
            else
            {
                File.WriteAllText(endpointsDest, """{"Version":1,"ManifestType":"Build","Endpoints":[]}""");
            }

            Environment.SetEnvironmentVariable("LOCALAPPDATA", localAppData);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

            await using var app = Program.BuildWebApplication(
                args: ["--no-browser"],
                contentRootOverride: contentRoot,
                appUrl: "http://127.0.0.1:5062/",
                openBrowser: false,
                bootHost: null,
                openBrowserOverride: url => opened = url);

            Assert.NotNull(app.Services.GetService(typeof(SeaweedFSOptions)));
            Assert.NotNull(app.Services.GetService(typeof(ScribeDBOptions)));
            Assert.NotNull(app.Services.GetService(typeof(AssetCommands)));
            Assert.NotNull(app.Services.GetService(typeof(ThumbnailGenerator)));
            using (var scope = app.Services.CreateScope())
            {
                Assert.NotNull(scope.ServiceProvider.GetService(typeof(ComfyCloudService)));
            }

            var seaweed = (SeaweedFSOptions)app.Services.GetService(typeof(SeaweedFSOptions))!;
            Assert.Equal(contentRoot, seaweed.ContentRootPath);
            Assert.Null(opened);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", prevLocal);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", prevEnv);
            try { Directory.SetCurrentDirectory(prevCwd); } catch { /* ignore */ }
            try { Directory.Delete(contentRoot, recursive: true); } catch { /* ignore */ }
            try { Directory.Delete(localAppData, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void BuildWebApplication_MissingSeaweedSection_Throws()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"scribe-build-miss-{Guid.NewGuid():N}");
        var localAppData = Path.Combine(Path.GetTempPath(), $"scribe-lda-miss-{Guid.NewGuid():N}");
        Directory.CreateDirectory(contentRoot);
        Directory.CreateDirectory(Path.Combine(contentRoot, "wwwroot"));
        Directory.CreateDirectory(localAppData);
        File.WriteAllText(
            Path.Combine(contentRoot, "appsettings.json"),
            """{ "Urls": "http://127.0.0.1:0" }""");

        var prevLocal = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        var prevEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var prevCwd = Directory.GetCurrentDirectory();
        try
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", localAppData);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

            var ex = Assert.Throws<InvalidOperationException>(() =>
                Program.BuildWebApplication(
                    args: [],
                    contentRootOverride: contentRoot,
                    appUrl: "http://127.0.0.1:5062/",
                    openBrowser: false,
                    bootHost: null));
            Assert.Contains("SeaweedFS", ex.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", prevLocal);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", prevEnv);
            try { Directory.SetCurrentDirectory(prevCwd); } catch { /* ignore */ }
            try { Directory.Delete(contentRoot, recursive: true); } catch { /* ignore */ }
            try { Directory.Delete(localAppData, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void TryWriteProcessRegistry_WritesPidFile()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-reg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            Program.TryWriteProcessRegistry(root);
            Assert.True(File.Exists(ScribeProcessRegistry.ResolvePath(root)));
            Assert.True(ScribeProcessRegistry.TryReadPid(root, out var pid));
            Assert.Equal(Environment.ProcessId, pid);
            ScribeProcessRegistry.Clear(root);
            Assert.False(File.Exists(ScribeProcessRegistry.ResolvePath(root)));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }
}
