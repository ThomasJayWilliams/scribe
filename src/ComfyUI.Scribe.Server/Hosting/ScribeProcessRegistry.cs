using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Records the Scribe host PID (same idea as Seaweed's process-registry.json)
    /// so relaunch / tooling can see the durable background process.
    /// </summary>
    public static class ScribeProcessRegistry
    {
        public const string FileName = "scribe-process-registry.json";

        public static string ResolvePath(string contentRoot)
        {
            return Path.Combine(contentRoot, FileName);
        }

        public static void Write(string contentRoot)
        {
            var path = ResolvePath(contentRoot);
            var payload = "{\"scribeId\":"
                + Environment.ProcessId.ToString(CultureInfo.InvariantCulture)
                + "}";
            File.WriteAllText(path, payload);
        }

        public static void Clear(string contentRoot)
        {
            var path = ResolvePath(contentRoot);
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // Best-effort cleanup on shutdown.
            }
        }

        public static bool TryReadPid(string contentRoot, out int pid)
        {
            pid = 0;
            var path = ResolvePath(contentRoot);
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                pid = document.RootElement.GetProperty("scribeId").GetInt32();
                return pid > 0;
            }
            catch (Exception ex) when (ex is JsonException or IOException or KeyNotFoundException or InvalidOperationException)
            {
                return false;
            }
        }

        public static bool IsRegisteredProcessAlive(string contentRoot)
        {
            if (!TryReadPid(contentRoot, out var pid))
            {
                return false;
            }

            try
            {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return false;
            }
        }
    }
}
