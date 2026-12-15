namespace Scribe.Server.Tests;

/// <summary>
/// Serializes tests that touch <see cref="AppUpdatePlatform.IsSupportedOverride"/>.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AppUpdateTestCollection
{
    public const string Name = "AppUpdate";
}
