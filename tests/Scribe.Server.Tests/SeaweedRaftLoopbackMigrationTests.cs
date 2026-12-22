using System.Text;
using Microsoft.Extensions.Logging.Abstractions;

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

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(
                root,
                9333,
                NullLogger.Instance));
            Assert.False(File.Exists(layout.Logs));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentException>(() =>
            SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(" ", 9333));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(Path.GetTempPath(), 0));
        Assert.Equal("127.0.0.1:9333", SeaweedRaftLoopbackMigration.LoopbackMasterId(9333));
    }

    [Fact]
    public void Reset_MetaDirectoryWithoutRaftStores_IsNoOp()
    {
        var root = CreateTempRoot();
        try
        {
            var meta = Path.Combine(root, "m9333");
            Directory.CreateDirectory(meta);
            Directory.CreateDirectory(Path.Combine(meta, SeaweedRaftLoopbackMigration.SnapshotsDirectoryName));
            File.WriteAllText(Path.Combine(meta, SeaweedRaftLoopbackMigration.MaxVolumeIdFileName), "8");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(Path.Combine(meta, SeaweedRaftLoopbackMigration.MaxVolumeIdFileName)));

            Directory.Delete(Path.Combine(meta, SeaweedRaftLoopbackMigration.SnapshotsDirectoryName));
            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_OnlyStableFileWithLoopback_IsIdempotent()
    {
        var root = CreateTempRoot();
        try
        {
            var meta = Path.Combine(root, "m9333");
            Directory.CreateDirectory(meta);
            var stable = Path.Combine(meta, SeaweedRaftLoopbackMigration.StableFileName);
            File.WriteAllText(stable, "vote:127.0.0.1:9333");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(stable));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_SnapshotsOnlyLanMembership_DeletesSnapshots()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: false, withSnapshot: true);
            File.Delete(layout.Logs);
            File.Delete(layout.Stable);

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(Directory.Exists(layout.Snapshots));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LanAndLoopbackMembers_DeletesRaftStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: true, loopbackMember: true, withSnapshot: false);

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(File.Exists(layout.Logs));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LoopbackMembershipInLogsWithoutSnapshotMeta_IsIdempotent()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            File.Delete(Path.Combine(layout.Snapshots, "1-2-3", "meta.json"));

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_TempSnapshotDirectory_IsIgnored()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: false);
            var tmp = Path.Combine(layout.Snapshots, "1-2-3.tmp");
            Directory.CreateDirectory(tmp);
            File.WriteAllText(
                Path.Combine(tmp, "meta.json"),
                SnapshotMeta("127.0.0.1:9333"));

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_InvalidSnapshotMeta_FallsBackToByteScan()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "meta.json"), "{not-json");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "state.bin"), "127.0.0.1:9333");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_SnapshotMetaWithoutConfiguration_FallsBackToByteScan()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "meta.json"), """{"Version":1}""");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "state.bin"), "127.0.0.1:9333");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_SnapshotMetaWithoutServers_FallsBackToByteScan()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            File.WriteAllText(
                Path.Combine(layout.Snapshots, "1-2-3", "meta.json"),
                """{"Configuration":{"Servers":"none"}}""");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "state.bin"), "127.0.0.1:9333");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_SnapshotServersWithInvalidIds_FallsBackToByteScan()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            File.WriteAllText(
                Path.Combine(layout.Snapshots, "1-2-3", "meta.json"),
                """{"Configuration":{"Servers":[{"ID":""},{"ID":"noport"},{"ID":"host:"},{"ID":"127.0.0.1:notaport"},{"ID":"127.0.0.1:19333"},{"ID":1},{"Suffrage":0}]}}""");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "state.bin"), "127.0.0.1:9333");

            Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LockedSnapshotMeta_FallsBackToByteScan()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: true, snapshotMember: "127.0.0.1:9333");
            var metaPath = Path.Combine(layout.Snapshots, "1-2-3", "meta.json");
            File.WriteAllText(Path.Combine(layout.Snapshots, "1-2-3", "state.bin"), "127.0.0.1:9333");

            using (new FileStream(metaPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            }

            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_EmptyRaftFilesWithoutIds_DeletesRaftStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: false, withSnapshot: false);
            File.WriteAllBytes(layout.Logs, []);
            File.WriteAllBytes(layout.Stable, []);

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(File.Exists(layout.Logs));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_LockedLogsFile_UsesRemainingStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: true, withSnapshot: false);

            using (new FileStream(layout.Logs, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.False(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            }

            Assert.True(File.Exists(layout.Logs));
        }
        finally
        {
            TryDelete(root);
        }
    }

    [Fact]
    public void Reset_NonMasterPortInLogs_DeletesRaftStores()
    {
        var root = CreateTempRoot();
        try
        {
            var layout = SeedDataDir(root, lanMember: false, loopbackMember: false, withSnapshot: false);
            File.WriteAllText(layout.Logs, "peer 192.168.0.100:19333 and 999.1.1.1:9333x");
            File.WriteAllText(layout.Stable, "vote");

            Assert.True(SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(root, 9333));
            Assert.False(File.Exists(layout.Logs));
            AssertPreserved(layout);
        }
        finally
        {
            TryDelete(root);
        }
    }

    private static string SnapshotMeta(string member) =>
        "{\"Version\":1,\"ID\":\"1-2-3\",\"Index\":2,\"Term\":1,\"Configuration\":{\"Servers\":[{\"Suffrage\":0,\"ID\":\"" +
        member +
        "\",\"Address\":\"" + member.Replace(":9333", ":19333", StringComparison.Ordinal) +
        "\"}]},\"ConfigurationIndex\":1,\"Size\":4}";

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
            logsPayload.Append(" 192.168.0.100:9333");
        }

        if (loopbackMember)
        {
            logsPayload.Append(" 127.0.0.1:9333");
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
            File.WriteAllText(Path.Combine(snapshotDir, "meta.json"), SnapshotMeta(snapshotMember));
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
