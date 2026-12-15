namespace Scribe.Server;

public sealed class UpdateStatusResponse
{
    public required string CurrentVersion { get; init; }

    /// <summary>upToDate | available | disabled | error | unsupported</summary>
    public required string State { get; init; }

    /// <summary>win-x64 or win-arm64 when updates are considered.</summary>
    public string? Architecture { get; init; }

    public string? LatestVersion { get; init; }

    public string? ReleaseName { get; init; }

    public string? ReleaseUrl { get; init; }

    public string? MsiAssetName { get; init; }

    public string? MsiUrl { get; init; }

    public bool CanInstall { get; init; }

    public string? Message { get; init; }
}

public sealed class UpdateApplyResponse
{
    public required bool Accepted { get; init; }

    public string? Message { get; init; }

    public string? TargetVersion { get; init; }
}
