namespace Scribe.Server.Tests;

/// <summary>
/// Platform launcher for the Python fake ExifTool: a shell script on Unix and a
/// .cmd on Windows (ExiftoolWrapper starts the configured path directly).
/// </summary>
internal static class FakeExiftoolLauncher
{
    public static string FileName => OperatingSystem.IsWindows() ? "fake-exiftool.cmd" : "fake-exiftool.sh";

    public static string Script => OperatingSystem.IsWindows()
        ? "@echo off\r\npython \"%~dp0fake-exiftool.py\" %*\r\n"
        : "#!/bin/sh\nexec python3 \"$(dirname \"$0\")/fake-exiftool.py\" \"$@\"\n";
}
