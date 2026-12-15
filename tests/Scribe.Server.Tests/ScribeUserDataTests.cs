namespace Scribe.Server.Tests;

public sealed class ScribeUserDataTests
{
    [Fact]
    public void EnsureLayoutAndMigrate_MovesLegacyDatabaseAndSeaweedData()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "scribe-user-data-" + Guid.NewGuid().ToString("N"));
        var legacyDb = Path.Combine(contentRoot, DataConstants.DBName);
        var legacySeaweed = Path.Combine(contentRoot, "seaweed", "data");
        var marker = Path.Combine(legacySeaweed, "volume.dat");

        try
        {
            Directory.CreateDirectory(legacySeaweed);
            File.WriteAllText(legacyDb, "db");
            File.WriteAllText(marker, "seaweed");

            // Point LocalAppData at an isolated folder for this test.
            var isolatedLocal = Path.Combine(Path.GetTempPath(), "scribe-local-" + Guid.NewGuid().ToString("N"));
            var previous = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            try
            {
                Environment.SetEnvironmentVariable("LOCALAPPDATA", isolatedLocal);
                var paths = ScribeUserData.EnsureLayoutAndMigrate(contentRoot);

                Assert.Equal(Path.Combine(isolatedLocal, "Scribe"), paths.Root);
                Assert.True(File.Exists(paths.DatabasePath));
                Assert.False(File.Exists(legacyDb));
                Assert.True(Directory.Exists(paths.SeaweedDataDirectory));
                Assert.True(File.Exists(Path.Combine(paths.SeaweedDataDirectory, "volume.dat")));
                Assert.False(Directory.Exists(legacySeaweed));
            }
            finally
            {
                Environment.SetEnvironmentVariable("LOCALAPPDATA", previous);
                if (Directory.Exists(isolatedLocal))
                {
                    Directory.Delete(isolatedLocal, recursive: true);
                }
            }
        }
        finally
        {
            if (Directory.Exists(contentRoot))
            {
                Directory.Delete(contentRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void EnsureLayoutAndMigrate_MovesProcessRegistry()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "scribe-user-data-" + Guid.NewGuid().ToString("N"));
        var isolatedLocal = Path.Combine(Path.GetTempPath(), "scribe-local-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        try
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", isolatedLocal);
            Directory.CreateDirectory(Path.Combine(contentRoot, "seaweed"));
            File.WriteAllText(Path.Combine(contentRoot, "seaweed", "process-registry.json"), "{\"seaweedId\":1}");

            var paths = ScribeUserData.EnsureLayoutAndMigrate(contentRoot);
            Assert.True(File.Exists(paths.SeaweedProcessRegistryPath));
            Assert.False(File.Exists(Path.Combine(contentRoot, "seaweed", "process-registry.json")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", previous);
            if (Directory.Exists(contentRoot))
            {
                Directory.Delete(contentRoot, recursive: true);
            }

            if (Directory.Exists(isolatedLocal))
            {
                Directory.Delete(isolatedLocal, recursive: true);
            }
        }
    }

    [Fact]
    public void EnsureLayoutAndMigrate_KeepsExistingLocalAppData()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "scribe-user-data-" + Guid.NewGuid().ToString("N"));
        var isolatedLocal = Path.Combine(Path.GetTempPath(), "scribe-local-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("LOCALAPPDATA");

        try
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", isolatedLocal);
            Directory.CreateDirectory(Path.Combine(contentRoot, "seaweed", "data"));
            File.WriteAllText(Path.Combine(contentRoot, DataConstants.DBName), "legacy");
            File.WriteAllText(Path.Combine(contentRoot, "seaweed", "data", "old.dat"), "old");

            Directory.CreateDirectory(Path.Combine(isolatedLocal, "Scribe", "seaweed", "data"));
            File.WriteAllText(Path.Combine(isolatedLocal, "Scribe", DataConstants.DBName), "current");
            File.WriteAllText(Path.Combine(isolatedLocal, "Scribe", "seaweed", "data", "new.dat"), "new");

            var paths = ScribeUserData.EnsureLayoutAndMigrate(contentRoot);

            Assert.Equal("current", File.ReadAllText(paths.DatabasePath));
            Assert.True(File.Exists(Path.Combine(paths.SeaweedDataDirectory, "new.dat")));
            Assert.True(File.Exists(Path.Combine(contentRoot, DataConstants.DBName)));
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", previous);
            if (Directory.Exists(contentRoot))
            {
                Directory.Delete(contentRoot, recursive: true);
            }

            if (Directory.Exists(isolatedLocal))
            {
                Directory.Delete(isolatedLocal, recursive: true);
            }
        }
    }
}
