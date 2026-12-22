namespace Scribe.Server.Tests;

[Collection(ProcessDirectoryTestCollection.Name)]
public sealed class TestWorkingDirectoryTests
{
    [Fact]
    public void Capture_WhenCurrentDirectoryWasDeleted_RestoresExistingDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-cwd-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var previous = TestWorkingDirectory.Capture();
        try
        {
            Directory.SetCurrentDirectory(root);
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException) when (OperatingSystem.IsWindows())
            {
                // Windows refuses to delete the process cwd; Capture still works.
            }

            var resolved = ProcessDirectory.GetCurrentOrBase();
            Assert.False(string.IsNullOrWhiteSpace(resolved));

            var captured = TestWorkingDirectory.Capture();
            Assert.True(Directory.Exists(captured));
            Assert.Equal(captured, Directory.GetCurrentDirectory());

            var options = new SeaweedFSOptions
            {
                Host = "127.0.0.1",
                WeedExecutableName = "weed",
                WeedWorkingDirName = "seaweed",
                DataDirName = "data",
                AssetsDirName = "assets",
                ProcessRegistryPath = "process-registry.json"
            };
            Assert.Equal(
                Path.Combine(ProcessDirectory.GetCurrentOrBase(), "seaweed"),
                options.ResolveWeedWorkingDirectory());
        }
        finally
        {
            TestWorkingDirectory.Restore(previous);
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void GetCurrentOrBase_WhenReaderSucceeds_ReturnsReaderValue()
    {
        Assert.Equal("/cwd", ProcessDirectory.GetCurrentOrBase(() => "/cwd"));
    }

    [Fact]
    public void GetCurrentOrBase_WhenCwdFileMissing_FallsBackToBaseDirectory()
    {
        var resolved = ProcessDirectory.GetCurrentOrBase(
            () => throw new FileNotFoundException("Unable to find the specified file."));
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)),
            resolved);
    }

    [Fact]
    public void GetCurrentOrBase_WhenCwdDirectoryMissing_FallsBackToBaseDirectory()
    {
        var resolved = ProcessDirectory.GetCurrentOrBase(
            () => throw new DirectoryNotFoundException("cwd missing"));
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)),
            resolved);
    }
}
