using System.Text;

namespace Scribe.Server.Tests;

public sealed class SeaweedRaftLoopbackMigrationTests
{
    [Fact]
    public void BuildWeedStartArguments_PinsLoopbackAndKeepsFilerDirHashicorp()
    {
        var args = SeaweedRaftLoopbackMigration.BuildWeedStartArguments(@"C:\data\seaweed");

        Assert.Equal(
            [
                "server",
                "-filer",
                @"-dir=C:\data\seaweed",
                "-ip=127.0.0.1",
                "-master.raftHashicorp",
                "-master.peers=none"
            ],
            args);
    }

    [Fact]
    public void Reset_NoMetaDirectory_IsNoOp()
    {
        var root = CreateTempRoot();
        try
        {
            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LanMembershipInLogs_DeletesRaftStoresAndKeepsVolumesFilerAndMaxVolumeId()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: true, loopbackMember: false, withSnapshot: false);

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));

            Assert.False(File.Exists(layout.Logs));
            Assert.False(File.Exists(layout.Stable));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LanMembershipInSnapshot_DeletesRaftStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: false, withSnapshot: true, snapshotMember: "192.168.0.100:9333");

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));

            Assert.False(File.Exists(layout.Logs));
            Assert.False(Directory.Exists(layout.Snapshots));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LoopbackMembership_IsIdempotent()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            var logsBefore = File.ReadAllBytes(layout.Logs);
            var maxVolumeBefore = File.ReadAllText(layout.MaxVolumeId);

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));

            Assert.Equal(logsBefore, File.ReadAllBytes(layout.Logs));
            Assert.True(File.Exists(layout.Stable));
            Assert.True(Directory.Exists(layout.Snapshots));
            Assert.Equal(maxVolumeBefore, File.ReadAllText(layout.MaxVolumeId));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_UnknownMembership_DeletesRaftStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: false, withSnapshot: false);

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(File.Exists(layout.Logs));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    private static SeedLayout SeedDataDir(
        string dataDirectory,
        bool lanMember,
        bool loopbackMember,
        bool withSnapshot,
        string snapshotMember = "192.168.0.100:9333")
    {
        var meta = Path.Combine(dataDirectory, "m9333");
        Directory.CreateDirectory(meta);

        var logsPayload = new StringBuilder("raft-log");
        if (lanMember)
        {
            logsPayload.Append("192.168.0.100:9333");
        }

        if (loopbackMember)
        {
            logsPayload.Append("127.0.0.1:9333");
        }

        var logs = Path.Combine(meta, SeaweedRaftLoopbackMigration.LogsFileName);
        var stable = Path.Combine(meta, SeaweedRaftLoopbackMigration.StableFileName);
        File.WriteAllText(logs, logsPayload.ToString());
        File.WriteAllText(stable, loopbackMember ? "vote:127.0.0.1:9333" : "vote");

        var snapshots = Path.Combine(meta, SeaweedRaftLoopbackMigration.SnapshotsDirectoryName);
        if (withSnapshot)
        {
            var snapshotDir = Path.Combine(snapshots, "1-2-3");
            Directory.CreateDirectory(snapshotDir);
            File.WriteAllText(
                Path.Combine(snapshotDir, "meta.json"),
                "{\"Version\":1,\"ID\":\"1-2-3\",\"Index\":2,\"Term\":1,\"Configuration\":{\"Servers\":[{\"Suffrage\":0,\"ID\":\"" +
                snapshotMember +
                "\",\"Address\":\"" + snapshotMember.Replace(":9333", ":19333", StringComparison.Ordinal) +
                "\"}]},\"ConfigurationIndex\":1,\"Size\":4}");
            File.WriteAllText(Path.Combine(snapshotDir, "state.bin"), "fsm");
        }

        var maxVolumeId = Path.Combine(meta, SeaweedRaftLoopbackMigration.MaxVolumeIdFileName);
        File.WriteAllText(maxVolumeId, "8");

        var volumeDat = Path.Combine(dataDirectory, "1.dat");
        var volumeIdx = Path.Combine(dataDirectory, "1.idx");
        File.WriteAllBytes(volumeDat, [1, 2, 3]);
        File.WriteAllBytes(volumeIdx, [4, 5, 6]);

        var filer = Path.Combine(dataDirectory, "filerldb2");
        Directory.CreateDirectory(filer);
        File.WriteAllText(Path.Combine(filer, "CURRENT"), "filer");

        return new SeedLayout(logs, stable, snapshots, maxVolumeId, volumeDat, volumeIdx, filer);
    }

    private static void AssertPreserved(SeedLayout layout)
    {
        Assert.True(File.Exists(layout.MaxVolumeId));
        Assert.Equal("8", File.ReadAllText(layout.MaxVolumeId));
        Assert.True(File.Exists(layout.VolumeDat));
        Assert.True(File.Exists(layout.VolumeIdx));
        Assert.True(File.Exists(Path.Combine(layout.Filer, "CURRENT")));
    }

    private static string CreateTempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-raft-mig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    private static void TryDelete(string root)
    {
        try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
    }

    private sealed record SeedLayout(
        string Logs,
        string Stable,
        string Snapshots,
        string MaxVolumeId,
        string VolumeDat,
        string VolumeIdx,
        string Filer);
}
