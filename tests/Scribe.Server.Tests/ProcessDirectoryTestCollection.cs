namespace Scribe.Server.Tests;

/// <summary>
/// Serializes tests that change the process working directory, including
/// <see cref="Program.BuildWebApplication"/> which pins cwd to ContentRoot.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessDirectoryTestCollection
{
    public const string Name = "ProcessDirectory";
}
