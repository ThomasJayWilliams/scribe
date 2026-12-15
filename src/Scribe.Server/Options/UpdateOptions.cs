namespace Scribe.Server;

public sealed class UpdateOptions
{
    public const string SectionName = "Updates";

    /// <summary>
    /// Master switch from config. Debug / <c>dotnet run</c> builds still force-disable in code.
    /// </summary>
    public bool Enabled { get; set; } = true;

    public string GitHubOwner { get; set; } = "ThomasJayWilliams";

    public string GitHubRepo { get; set; } = "scribe";

    /// <summary>Release asset for Windows x64 MSI.</summary>
    public string MsiAssetNameX64 { get; set; } = "Scribe-win-x64.msi";

    /// <summary>Release asset for Windows arm64 MSI.</summary>
    public string MsiAssetNameArm64 { get; set; } = "Scribe-win-arm64.msi";

    /// <summary>Legacy single-asset name (older releases); used as x64 fallback only.</summary>
    public string LegacyMsiAssetName { get; set; } = "Scribe.msi";
}
