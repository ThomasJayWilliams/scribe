namespace Scribe.Server.Tests;

/// <summary>
/// Process cwd is shared across parallel tests. On Linux a test can delete the
/// directory that is currently cwd; later <see cref="Directory.GetCurrentDirectory"/>
/// then throws <see cref="FileNotFoundException"/>. Capture and restore through a
/// directory that still exists.
/// </summary>
internal static class TestWorkingDirectory
{
    internal static readonly string StableDirectory =
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));

    internal static string Capture()
    {
        try
        {
            var current = Directory.GetCurrentDirectory();
            if (Directory.Exists(current))
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(current));
            }
        }
        catch (Exception ex) when (IsMissingCurrentDirectory(ex))
        {
            // Fall through and pin cwd to a directory that still exists.
        }

        Restore(StableDirectory);
        return StableDirectory;
    }

    internal static void Restore(string? directory)
    {
        var target = directory;
        if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target))
        {
            target = StableDirectory;
        }

        try
        {
            Directory.SetCurrentDirectory(target);
        }
        catch (Exception ex) when (IsMissingCurrentDirectory(ex) || ex is IOException)
        {
            Directory.SetCurrentDirectory(StableDirectory);
        }
    }

    private static bool IsMissingCurrentDirectory(Exception ex) =>
        ex is FileNotFoundException or DirectoryNotFoundException;
}
