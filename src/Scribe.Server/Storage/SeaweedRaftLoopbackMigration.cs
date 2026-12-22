using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Scribe.Server
{
    /// <summary>
    /// Hashicorp raft stores the master voter as the advertised <c>-ip:port</c>.
    /// Older Scribe installs used the DHCP LAN address, so a lease change (or
    /// pinning <c>-ip=127.0.0.1</c>) leaves the node unable to elect. When
    /// membership is not the loopback master id, delete only the raft stores
    /// and keep volume files, filer LevelDB, and <c>max_volume_id</c>.
    /// </summary>
    internal static class SeaweedRaftLoopbackMigration
    {
        internal const string LogsFileName = "logs.dat";
        internal const string StableFileName = "stable.dat";
        internal const string SnapshotsDirectoryName = "snapshots";
        internal const string MaxVolumeIdFileName = "max_volume_id";

        /// <summary>
        /// Returns true when raft stores were deleted so weed can bootstrap a
        /// loopback cluster. Idempotent when membership is already loopback or
        /// no raft stores exist.
        /// </summary>
        internal static bool ResetIfMembershipIsNotLoopback(
            string dataDirectory,
            int masterPort,
            ILogger? logger = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(masterPort);

            var metaDirectory = Path.Combine(
                dataDirectory,
                "m" + masterPort.ToString(CultureInfo.InvariantCulture));
            if (!Directory.Exists(metaDirectory) || !HasRaftStores(metaDirectory))
            {
                return false;
            }

            var loopbackMasterId = LoopbackMasterId(masterPort);
            if (IsLoopbackOnlyMembership(metaDirectory, masterPort, loopbackMasterId))
            {
                return false;
            }

            DeleteRaftStores(metaDirectory);
            logger?.LogInformation(
                "Reset SeaweedFS raft stores in {MetaDirectory} because membership is not {LoopbackMasterId}.",
                metaDirectory,
                loopbackMasterId);
            return true;
        }

        internal static string LoopbackMasterId(int masterPort) =>
            SeaweedConstants.LoopbackIp + ":" + masterPort.ToString(CultureInfo.InvariantCulture);

        internal static string[] BuildWeedStartArguments(string dataDirectory) =>
        [
            "server",
            "-filer",
            "-dir=" + dataDirectory,
            "-ip=" + SeaweedConstants.LoopbackIp,
            "-master.raftHashicorp",
            "-master.peers=none"
        ];

        private static bool HasRaftStores(string metaDirectory)
        {
            if (File.Exists(Path.Combine(metaDirectory, LogsFileName)) ||
                File.Exists(Path.Combine(metaDirectory, StableFileName)))
            {
                return true;
            }

            var snapshots = Path.Combine(metaDirectory, SnapshotsDirectoryName);
            return Directory.Exists(snapshots) &&
                   Directory.EnumerateFileSystemEntries(snapshots).Any();
        }

        private static bool IsLoopbackOnlyMembership(
            string metaDirectory,
            int masterPort,
            string loopbackMasterId)
        {
            var memberIds = CollectMasterMemberIds(metaDirectory, masterPort);
            if (memberIds.Count == 0)
            {
                return false;
            }

            foreach (var memberId in memberIds)
            {
                if (!string.Equals(memberId, loopbackMasterId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static HashSet<string> CollectMasterMemberIds(string metaDirectory, int masterPort)
        {
            var memberIds = new HashSet<string>(StringComparer.Ordinal);
            CollectSnapshotMemberIds(metaDirectory, masterPort, memberIds);
            CollectFileMemberIds(Path.Combine(metaDirectory, LogsFileName), masterPort, memberIds);
            CollectFileMemberIds(Path.Combine(metaDirectory, StableFileName), masterPort, memberIds);

            var snapshots = Path.Combine(metaDirectory, SnapshotsDirectoryName);
            if (Directory.Exists(snapshots))
            {
                foreach (var file in Directory.EnumerateFiles(snapshots, "*", SearchOption.AllDirectories))
                {
                    CollectFileMemberIds(file, masterPort, memberIds);
                }
            }

            return memberIds;
        }

        private static void CollectSnapshotMemberIds(
            string metaDirectory,
            int masterPort,
            HashSet<string> memberIds)
        {
            var snapshots = Path.Combine(metaDirectory, SnapshotsDirectoryName);
            if (!Directory.Exists(snapshots))
            {
                return;
            }

            foreach (var snapshotDirectory in Directory.EnumerateDirectories(snapshots))
            {
                if (snapshotDirectory.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var metaPath = Path.Combine(snapshotDirectory, "meta.json");
                if (!File.Exists(metaPath))
                {
                    continue;
                }

                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(metaPath));
                    if (!document.RootElement.TryGetProperty("Configuration", out var configuration) ||
                        !configuration.TryGetProperty("Servers", out var servers) ||
                        servers.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var server in servers.EnumerateArray())
                    {
                        if (server.TryGetProperty("ID", out var idElement) &&
                            idElement.ValueKind == JsonValueKind.String)
                        {
                            AddMasterMemberId(idElement.GetString(), masterPort, memberIds);
                        }
                    }
                }
            catch (JsonException)
            {
                // Fall through to the byte scan of snapshot files.
            }
            catch (IOException)
            {
                // Fall through to the byte scan of snapshot files.
            }
            }
        }

        private static void CollectFileMemberIds(string path, int masterPort, HashSet<string> memberIds)
        {
            if (!File.Exists(path))
            {
                return;
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (IOException)
            {
                return;
            }

            if (bytes.Length == 0)
            {
                return;
            }

            // Hashicorp raft stores voter ids as length-prefixed / msgpack strings,
            // so the HTTP master id appears as ASCII inside logs.dat and stable.dat.
            var text = Encoding.Latin1.GetString(bytes);
            try
            {
                foreach (Match match in MasterIdPattern.Matches(text))
                {
                    if (int.TryParse(match.Groups["port"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) &&
                        port == masterPort)
                    {
                        memberIds.Add(match.Groups["id"].Value + ":" + match.Groups["port"].Value);
                    }
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // Unknown membership: force a raft-store reset rather than keep a LAN voter.
                memberIds.Add("timeout:" + masterPort.ToString(CultureInfo.InvariantCulture));
            }
        }

        private static void AddMasterMemberId(string? rawId, int masterPort, HashSet<string> memberIds)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                return;
            }

            var id = rawId.Trim();
            var separator = id.LastIndexOf(':');
            if (separator <= 0 || separator == id.Length - 1)
            {
                return;
            }

            if (int.TryParse(id[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var port) &&
                port == masterPort)
            {
                memberIds.Add(id);
            }
        }

        private static void DeleteRaftStores(string metaDirectory)
        {
            DeleteFileIfExists(Path.Combine(metaDirectory, LogsFileName));
            DeleteFileIfExists(Path.Combine(metaDirectory, StableFileName));

            var snapshots = Path.Combine(metaDirectory, SnapshotsDirectoryName);
            if (Directory.Exists(snapshots))
            {
                Directory.Delete(snapshots, recursive: true);
            }
        }

        private static void DeleteFileIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static readonly Regex MasterIdPattern = new(
            @"(?<![0-9A-Za-z._\-])(?<id>(?:\d{1,3}\.){3}\d{1,3}|localhost):(?<port>\d{1,5})(?![0-9])",
            RegexOptions.CultureInvariant | RegexOptions.Compiled,
            TimeSpan.FromSeconds(1));
    }
}
