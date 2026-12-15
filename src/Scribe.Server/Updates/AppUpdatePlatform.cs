using System.Runtime.InteropServices;

namespace Scribe.Server;

/// <summary>
/// Shipping-only update gate: Debug / <c>dotnet run</c> builds never offer inline MSI updates.
/// </summary>
public static class AppUpdatePlatform
{
    /// <summary>Test hook only — production code must leave this null.</summary>
    internal static Func<bool>? IsSupportedOverride { get; set; }

    public static bool IsSupported
    {
        get
        {
            if (IsSupportedOverride is not null)
            {
                return IsSupportedOverride();
            }

#if DEBUG
            return false;
#else
            return OperatingSystem.IsWindows();
#endif
        }
    }

    public static string ResolveRuntimeId()
    {
        if (RuntimeInformation.OSArchitecture == Architecture.Arm64)
        {
            return "win-arm64";
        }

        return "win-x64";
    }

    public static IReadOnlyList<string> ResolveMsiAssetCandidates(UpdateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (RuntimeInformation.OSArchitecture == Architecture.Arm64)
        {
            return [options.MsiAssetNameArm64];
        }

        // x64 (and rare x86 hosts): prefer arch-specific, then legacy Scribe.msi.
        return [options.MsiAssetNameX64, options.LegacyMsiAssetName];
    }

    public static string Sha256AssetName(string msiAssetName) => msiAssetName + ".sha256";
}
