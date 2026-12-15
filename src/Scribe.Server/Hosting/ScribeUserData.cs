namespace Scribe.Server;

/// <summary>
/// Mutable user data under %LocalAppData%\Scribe so MSI MajorUpgrade can replace
/// Program Files without fighting the SQLite DB or Seaweed volume files.
/// </summary>
public static class ScribeUserData
{
    public const string FolderName = "Scribe";

    public static string ResolveRoot()
    {
        // Prefer LOCALAPPDATA when set (Windows default + test overrides).
        var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.IsNullOrWhiteSpace(localAppData))
        {
            // Non-Windows / unusual hosts: keep a predictable fallback next to the process.
            localAppData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".local",
                "share");
        }

        return Path.Combine(localAppData, FolderName);
    }

    public static string ResolveDatabasePath() =>
        Path.Combine(ResolveRoot(), DataConstants.DBName);

    public static string ResolveSeaweedDataDirectory() =>
        Path.Combine(ResolveRoot(), "seaweed", "data");

    public static string ResolveSeaweedProcessRegistryPath() =>
        Path.Combine(ResolveRoot(), "seaweed", "process-registry.json");

    /// <summary>
    /// Ensures LocalAppData folders exist and moves legacy install-/content-root data once.
    /// </summary>
    public static UserDataPaths EnsureLayoutAndMigrate(string contentRoot, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);

        var root = ResolveRoot();
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "seaweed"));

        var databasePath = ResolveDatabasePath();
        MigrateFileIfNeeded(
            Path.Combine(contentRoot, DataConstants.DBName),
            databasePath,
            logger,
            "SQLite database");

        var seaweedDataDir = ResolveSeaweedDataDirectory();
        MigrateDirectoryIfNeeded(
            Path.Combine(contentRoot, "seaweed", "data"),
            seaweedDataDir,
            logger,
            "Seaweed volume data");

        var registryPath = ResolveSeaweedProcessRegistryPath();
        MigrateFileIfNeeded(
            Path.Combine(contentRoot, "seaweed", "process-registry.json"),
            registryPath,
            logger,
            "Seaweed process registry");

        Directory.CreateDirectory(seaweedDataDir);

        return new UserDataPaths(root, databasePath, seaweedDataDir, registryPath);
    }

    private static void MigrateFileIfNeeded(
        string legacyPath,
        string destinationPath,
        ILogger? logger,
        string label)
    {
        if (File.Exists(destinationPath) || !File.Exists(legacyPath))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        try
        {
            File.Move(legacyPath, destinationPath);
            logger?.LogInformation("Migrated {Label} to {Destination}", label, destinationPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Copy(legacyPath, destinationPath, overwrite: false);
            logger?.LogWarning(
                ex,
                "Copied {Label} to {Destination} (legacy file left at {Legacy})",
                label,
                destinationPath,
                legacyPath);
        }
    }

    private static void MigrateDirectoryIfNeeded(
        string legacyPath,
        string destinationPath,
        ILogger? logger,
        string label)
    {
        if (!Directory.Exists(legacyPath))
        {
            return;
        }

        if (Directory.Exists(destinationPath))
        {
            // Already migrated (or fresh LocalAppData tree). Leave legacy in place.
            if (Directory.EnumerateFileSystemEntries(destinationPath).Any())
            {
                return;
            }

            // Empty destination: replace with legacy contents.
            try
            {
                Directory.Delete(destinationPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger?.LogWarning(ex, "Could not clear empty {Label} at {Destination}", label, destinationPath);
                return;
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        try
        {
            Directory.Move(legacyPath, destinationPath);
            logger?.LogInformation("Migrated {Label} to {Destination}", label, destinationPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CopyDirectory(legacyPath, destinationPath);
            logger?.LogWarning(
                ex,
                "Copied {Label} to {Destination} (legacy folder left at {Legacy})",
                label,
                destinationPath,
                legacyPath);
        }
    }

    private static void CopyDirectory(string sourceDir, string destinationDir)
    {
        Directory.CreateDirectory(destinationDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDir, file);
            var destFile = Path.Combine(destinationDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);
            File.Copy(file, destFile, overwrite: false);
        }
    }

    public sealed record UserDataPaths(
        string Root,
        string DatabasePath,
        string SeaweedDataDirectory,
        string SeaweedProcessRegistryPath);
}
