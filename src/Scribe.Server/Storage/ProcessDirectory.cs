namespace Scribe.Server;

/// <summary>
/// <see cref="Directory.GetCurrentDirectory"/> throws on Linux when the process
/// cwd was deleted. Fall back to the app base directory so startup can continue.
/// </summary>
internal static class ProcessDirectory
{
    internal static string GetCurrentOrBase()
    {
        try
        {
            return Directory.GetCurrentDirectory();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
        }
    }
}
