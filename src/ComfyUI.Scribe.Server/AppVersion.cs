namespace ComfyUI.Scribe.Server;

/// <summary>
/// Shipped version of ComfyUI Scribe. This type is the version to bump.
/// Scheme: v[Major].[Feature].[BugFix]
/// Major is a breaking change, Feature is a feature release,
/// and BugFix is a bug fix or other minor change.
/// Keep the matching Version properties in the project file on the same numbers.
/// </summary>
public static class AppVersion
{
    public const int Major = 1;
    public const int Feature = 11;
    public const int BugFix = 5;

    public static readonly string Display = $"v{Major}.{Feature}.{BugFix}";
}
