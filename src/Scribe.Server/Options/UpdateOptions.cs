namespace Scribe.Server;

public sealed class UpdateOptions
{
    public const string SectionName = "Updates";

    /// <summary>When false, Check for Updates reports disabled (dev / non-shipped hosts).</summary>
    public bool Enabled { get; set; } = true;

    public string GitHubOwner { get; set; } = "ThomasJayWilliams";

    public string GitHubRepo { get; set; } = "scribe";

    public string MsiAssetName { get; set; } = "Scribe.msi";

    public string Sha256AssetName { get; set; } = "Scribe.msi.sha256";
}
