using System.Globalization;
using System.Text.RegularExpressions;

namespace Scribe.Server;

public static partial class AppVersionComparer
{
    public static Version Current =>
        new(AppVersion.Major, AppVersion.Feature, AppVersion.BugFix);

    public static bool TryParse(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        // Accept 1.2.3 or 1.2.3.4; ignore pre-release suffixes like 1.2.3-beta.
        var match = VersionCoreRegex().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        if (!Version.TryParse(match.Value, out var parsed) || parsed is null)
        {
            return false;
        }

        version = parsed;
        return true;
    }

    public static int Compare(Version left, Version right) =>
        Normalize(left).CompareTo(Normalize(right));

    public static string Format(Version version) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"v{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}");

    private static Version Normalize(Version version) =>
        new(
            version.Major,
            version.Minor,
            version.Build < 0 ? 0 : version.Build,
            version.Revision < 0 ? 0 : version.Revision);

    [GeneratedRegex(@"^\d+(\.\d+){1,3}", RegexOptions.CultureInvariant)]
    private static partial Regex VersionCoreRegex();
}
