using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace Scribe.Server.Tests;

/// <summary>Shared fake ExifTool process for ingest/upload tests.</summary>
internal static class FakeExiftoolFactory
{
    public static (ExiftoolWrapper Wrapper, string Root, IDisposable Lifetime) Create()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-root-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var py = Path.Combine(fixtures, "fake-exiftool.py");
        var sh = Path.Combine(fixtures, "fake-exiftool.sh");
        if (!File.Exists(py) || !File.Exists(sh))
        {
            throw new FileNotFoundException($"Fake ExifTool fixtures missing under {fixtures}");
        }

        var destRel = Path.Combine("tools", FakeExiftoolLauncher.FileName);
        var destDir = Path.Combine(root, "tools");
        Directory.CreateDirectory(destDir);
        File.Copy(py, Path.Combine(destDir, "fake-exiftool.py"), overwrite: true);
        File.WriteAllText(Path.Combine(root, destRel), FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                Path.Combine(root, destRel),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = destRel
            })
            .Build();
        var env = new FakeEnv { ContentRootPath = root };
        var wrapper = new ExiftoolWrapper(config, env);
        return (wrapper, root, new RootCleanup(root));
    }

    private sealed class RootCleanup(string root) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }
            catch
            {
                // best-effort
            }
        }
    }

    private sealed class FakeEnv : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
