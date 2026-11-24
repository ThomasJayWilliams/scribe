using System.Diagnostics;
using System.Text.Json;
using ComfyUI.Scribe.Server.Controllers;

namespace ComfyUI.Scribe.Server.Storage;

/// <summary>
/// Starts weed.exe from the content root when the local master is down, and stops those child processes with the app.
/// An already running master is left alone. A missing executable keeps files in SQLite.
/// </summary>
public sealed class SeaweedHost : IDisposable
{
    private readonly SeaweedOptions _options;
    private readonly SeaweedStore _store;
    private readonly ILogger _logger;
    private readonly Queue<string> _lines = new();
    private readonly object _lineGate = new();
    private Process? _master;
    private Process? _volume;
    private bool _owned;
    private bool _disposed;

    public SeaweedHost(SeaweedOptions options, SeaweedStore store, ILogger logger)
    {
        _options = options;
        _store = store;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (await _store.MasterLooksReadyAsync(TimeSpan.FromSeconds(2), cancellationToken))
        {
            AdoptOwnedProcesses();
            if (await _store.VolumeIsRegisteredAsync(TimeSpan.FromSeconds(2), cancellationToken))
            {
                _store.MarkReady(true);
                _logger.LogInformation("SeaweedFS is already running on this computer.");
                return;
            }

            _logger.LogWarning("SeaweedFS master is running, and the volume server is not. Files stay in the library database.");
            return;
        }

        if (!File.Exists(_options.ExecutablePath))
        {
            _logger.LogInformation("SeaweedFS executable was not found. Files stay in the library database.");
            return;
        }

        try
        {
            Directory.CreateDirectory(_options.MasterDirectory);
            Directory.CreateDirectory(_options.VolumeDirectory);
            var limit = (FilesController.MaxUploadBytes / (1024 * 1024)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            _master = StartWeed(
                "master",
                "-ip=" + _options.BindIp,
                "-ip.bind=" + _options.BindIp,
                "-port=" + _options.MasterPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-peers=none",
                "-mdir=" + _options.MasterDirectory,
                "-telemetry=false",
                "-fileSizeLimitMB=" + limit);
            if (!await WaitAsync(static (store, token) => store.MasterLooksReadyAsync(TimeSpan.FromSeconds(2), token), TimeSpan.FromSeconds(30), cancellationToken))
            {
                _logger.LogWarning("SeaweedFS master did not start. Files stay in the library database. {Details}", RecentLines());
                StopOwned();
                return;
            }

            _volume = StartWeed(
                "volume",
                "-ip=" + _options.BindIp,
                "-ip.bind=" + _options.BindIp,
                "-port=" + _options.VolumePort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-mserver=" + _options.MasterAddress,
                "-dir=" + _options.VolumeDirectory,
                "-max=" + _options.MaxVolumes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-fileSizeLimitMB=" + limit);
            if (!await WaitAsync(static (store, token) => store.VolumeIsRegisteredAsync(TimeSpan.FromSeconds(2), token), TimeSpan.FromSeconds(30), cancellationToken))
            {
                _logger.LogWarning("SeaweedFS volume did not start. Files stay in the library database. {Details}", RecentLines());
                StopOwned();
                return;
            }

            _owned = true;
            WriteProcessFile();
            _store.MarkReady(true);
            _logger.LogInformation("SeaweedFS is running from the application folder.");
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "SeaweedFS did not start. Files stay in the library database.");
            StopOwned();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_owned)
            StopOwned();
    }

    private async Task<bool> WaitAsync(Func<SeaweedStore, CancellationToken, Task<bool>> probe, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_master is { HasExited: true } || _volume is { HasExited: true })
                return false;
            if (await probe(_store, cancellationToken))
                return true;
            await Task.Delay(200, cancellationToken);
        }

        return false;
    }

    private Process StartWeed(params string[] arguments)
    {
        var process = new Process();
        process.StartInfo.FileName = _options.ExecutablePath;
        process.StartInfo.WorkingDirectory = _options.MasterDirectory;
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        foreach (var argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);
        if (!process.Start())
            throw new InvalidOperationException("SeaweedFS did not start.");

        process.OutputDataReceived += (_, eventArgs) => Remember(eventArgs.Data);
        process.ErrorDataReceived += (_, eventArgs) => Remember(eventArgs.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private void AdoptOwnedProcesses()
    {
        if (!File.Exists(_options.ProcessFilePath))
            return;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(_options.ProcessFilePath));
            var masterId = document.RootElement.GetProperty("masterPid").GetInt32();
            var volumeId = document.RootElement.GetProperty("volumePid").GetInt32();
            var master = Process.GetProcessById(masterId);
            var volume = Process.GetProcessById(volumeId);
            if (!master.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase) || !volume.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase))
                return;

            _master = master;
            _volume = volume;
            _owned = true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or JsonException or IOException)
        {
            _master = null;
            _volume = null;
            _owned = false;
        }
    }

    private void WriteProcessFile()
    {
        if (_master is null || _volume is null)
            return;

        var directory = Path.GetDirectoryName(_options.ProcessFilePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(_options.ProcessFilePath, "{\"masterPid\":" + _master.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"volumePid\":" + _volume.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}");
    }

    private void StopOwned()
    {
        Stop(_volume);
        Stop(_master);
        _volume = null;
        _master = null;
        _owned = false;
        _store.MarkReady(false);
        try
        {
            if (File.Exists(_options.ProcessFilePath))
                File.Delete(_options.ProcessFilePath);
        }
        catch (IOException)
        {
        }
    }

    private static void Stop(Process? process)
    {
        if (process is null)
            return;

        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    private void Remember(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        lock (_lineGate)
        {
            _lines.Enqueue(line);
            while (_lines.Count > 40)
                _lines.Dequeue();
        }
    }

    private string RecentLines()
    {
        lock (_lineGate)
            return string.Join(" | ", _lines);
    }
}
