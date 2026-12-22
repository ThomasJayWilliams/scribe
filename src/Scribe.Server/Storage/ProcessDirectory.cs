namespace Scribe.Server;

/// <summary>
/// <see cref="Directory.GetCurrentDirectory"/> throws on Linux when the process
/// cwd was deleted. Fall back to the app base directory so startup can continue.
/// </summary>
internal static class ProcessDirectory
{
    internal static string GetCurrentOrBase() =>
        GetCurrentOrBase(Directory.GetCurrentDirectory);

    internal static string GetCurrentOrBase(Func<string> readCurrentDirectory)
    {
        try
        {
            return readCurrentDirectory();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
        }
    }
}
