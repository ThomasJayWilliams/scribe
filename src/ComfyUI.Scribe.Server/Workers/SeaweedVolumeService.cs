using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ComfyUI.Scribe.Server.Storage;

namespace ComfyUI.Scribe.Server
{
    public sealed class SeaweedVolumeService : IHostedService
    {
        private readonly ILogger<SeaweedVolumeService> _logger;
        private readonly SeaweedOptions _options;
        private readonly StorageIntermediator _intermediator;
        private Process? _masterProcess;
        private Process? _volumeProcess;

        public SeaweedVolumeService(
            ILogger<SeaweedVolumeService> logger,
            SeaweedOptions options,
            StorageIntermediator intermediator)
        {
            _intermediator = intermediator;
            _logger = logger;
            _options = options;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (await _intermediator.IsMasterRunning(cancellationToken))
            {
                AdoptOwnedProcesses();

                if (await _intermediator.IsVolumeRegistered(cancellationToken))
                {
                    _logger.LogInformation("SeaweedFS is already running on this computer.");

                    return;
                }

                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            if (!File.Exists(_options.ExecutablePath))
            {
                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            try
            {
                Directory.CreateDirectory(_options.MasterDirectory);
                Directory.CreateDirectory(_options.VolumeDirectory);

                var limit = (GeneralConstants.MaxUploadBytes / (1024 * 1024))
                    .ToString(CultureInfo.InvariantCulture);

                _masterProcess = StartProcess(
                    "master",
                    "-ip=" + _options.BindIp,
                    "-ip.bind=" + _options.BindIp,
                    "-port=" + _options.MasterPort.ToString(CultureInfo.InvariantCulture),
                    "-peers=none",
                    "-mdir=" + _options.MasterDirectory,
                    "-telemetry=false",
                    "-fileSizeLimitMB=" + limit);

                if (!await WaitAsync(static (inter, token) => inter.IsMasterRunning(token), TimeSpan.FromSeconds(30), cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS master did not start. Files stay in the library database.");

                    StopOwned();

                    return;
                }

                _volumeProcess = StartProcess(
                    "volume",
                    "-ip=" + _options.BindIp,
                    "-ip.bind=" + _options.BindIp,
                    "-port=" + _options.VolumePort.ToString(CultureInfo.InvariantCulture),
                    "-mserver=" + _options.MasterAddress,
                    "-dir=" + _options.VolumeDirectory,
                    "-max=" + _options.MaxVolumes.ToString(CultureInfo.InvariantCulture),
                    "-fileSizeLimitMB=" + limit);

                if (!await WaitAsync(static (inter, token) => inter.IsVolumeRegistered(token), TimeSpan.FromSeconds(30), cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS volume did not start. Files stay in the library database.");
                    StopOwned();
                    return;
                }

                WriteProcessFile();

                _logger.LogInformation("SeaweedFS is running from the application folder.");
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "SeaweedFS did not start. Files stay in the library database.");
                StopOwned();
            }
        }

        private void WriteProcessFile()
        {
            if (_masterProcess is null ||
                _volumeProcess is null)
            {
                return;
            }

            var directory = Path.GetDirectoryName(_options.ProcessFilePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_options.ProcessFilePath,
                "{\"masterPid\":" + _masterProcess.Id.ToString(CultureInfo.InvariantCulture) +
                ",\"volumePid\":" + _volumeProcess.Id.ToString(CultureInfo.InvariantCulture) + "}");
        }

        private async Task<bool> WaitAsync(Func<StorageIntermediator, CancellationToken, Task<bool>> probe, TimeSpan timeout, CancellationToken cancellationToken)
        {
            var deadline = DateTime.UtcNow + timeout;

            while (DateTime.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (_masterProcess is { HasExited: true } || _volumeProcess is { HasExited: true })
                {
                    return false;
                }

                if (await probe(_intermediator, cancellationToken))
                {
                    return true;
                }

                await Task.Delay(200, cancellationToken);
            }

            return false;
        }

        private Process StartProcess(params string[] arguments)
        {
            var process = new Process();

            process.StartInfo.FileName = _options.ExecutablePath;
            process.StartInfo.WorkingDirectory = _options.MasterDirectory;
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;

            foreach (var argument in arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }
            if (!process.Start())
            {
                throw new InvalidOperationException("SeaweedFS did not start.");
            }

            process.OutputDataReceived += (_, eventArgs) => _logger.LogInformation(eventArgs.Data);
            process.ErrorDataReceived += (_, eventArgs) => _logger.LogInformation(eventArgs.Data);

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

                if (!master.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase) ||
                    !volume.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase))
                    return;

                _masterProcess = master;
                _volumeProcess = volume;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or JsonException or IOException)
            {
                _masterProcess = null;
                _volumeProcess = null;
            }
        }

        private void StopOwned()
        {
            Stop(_volumeProcess);
            Stop(_masterProcess);

            _volumeProcess = null;
            _masterProcess = null;

            try
            {
                if (File.Exists(_options.ProcessFilePath))
                {
                    File.Delete(_options.ProcessFilePath);
                }
            }
            catch (IOException) { }
        }

        private static void Stop(Process? process)
        {
            if (process is null)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }

                process.WaitForExit(5000);
            }
            catch (Exception exception)
            when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopOwned();

            return Task.CompletedTask;
        }
    }
}