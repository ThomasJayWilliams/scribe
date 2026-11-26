using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    public sealed class SeeweadFSHostedService : IHostedService
    {
        private readonly ILogger<SeeweadFSHostedService> _logger;
        private readonly SeaweedFSOptions _options;
        private readonly SeaweedFSServerManager _processManager;
        private Process? _seaweedProcess;

        public SeeweadFSHostedService(
            ILogger<SeeweadFSHostedService> logger,
            SeaweedFSOptions options,
            SeaweedFSServerManager processManager)
        {
            _processManager = processManager;
            _logger = logger;
            _options = options;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (await _processManager.IsMasterRunning(cancellationToken))
            {
                AdoptOwnedProcesses();

                if (await _processManager.IsVolumeRunning(cancellationToken) &&
                    await _processManager.IsFilerRunning(cancellationToken))
                {
                    _logger.LogInformation("SeaweedFS is already running on this computer.");

                    await _processManager.InitializeAsync(cancellationToken);

                    return;
                }

                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            if (!File.Exists(_options.WeedPath))
            {
                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            try
            {
                Directory.CreateDirectory(_options.DataDir);

                var limit = (GeneralConstants.MaxUploadBytes / (1024 * 1024))
                    .ToString(CultureInfo.InvariantCulture);

                _seaweedProcess = StartProcess(
                    "master",
                    "-ip=" + _options.Host,
                    "-ip.bind=" + _options.Host,
                    "-port=" + _options.MasterPort.ToString(CultureInfo.InvariantCulture),
                    "-peers=none",
                    "-dir=" + _options.DataDir,
                    "-telemetry=false",
                    "-fileSizeLimitMB=" + limit);

                if (!await _processManager.IsMasterRunning(cancellationToken) ||
                    !await _processManager.IsVolumeRunning(cancellationToken) ||
                    !await _processManager.IsFilerRunning(cancellationToken) ||
                    !await _processManager.IsEndToEndTestsPass(cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS master did not start.");

                    StopOwned();

                    throw new InvalidOperationException("Failed to start SeaweedFS.");
                }

                await _processManager.InitializeAsync(cancellationToken);

                File.WriteAllText(
                    _options.ProcessRegistryPath,
                    "{\"seaweedId\":" + _seaweedProcess.Id.ToString(CultureInfo.InvariantCulture) + "}");
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "SeaweedFS did not start. Files stay in the library database.");

                StopOwned();
            }
        }

        private Process StartProcess(params string[] arguments)
        {
            var process = new Process();

            process.StartInfo.FileName = _options.WeedPath;
            process.StartInfo.WorkingDirectory = _options.DataDir;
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
            if (!File.Exists(_options.ProcessRegistryPath))
            {
                return;
            }

            try
            {
                using var document = JsonDocument.Parse(
                    File.ReadAllText(_options.ProcessRegistryPath));

                var seaweedId = document.RootElement.GetProperty("seaweedId").GetInt32();
                var seaweed = Process.GetProcessById(seaweedId);

                if (!seaweed.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _seaweedProcess = seaweed;
            }
            catch (Exception exception)
            when (exception is
                ArgumentException or
                InvalidOperationException or
                KeyNotFoundException or
                JsonException or
                IOException)
            {
                _seaweedProcess = null;
            }
        }

        private void StopOwned()
        {
            Stop(_seaweedProcess);

            _seaweedProcess = null;

            try
            {
                if (File.Exists(_options.ProcessRegistryPath))
                {
                    File.Delete(_options.ProcessRegistryPath);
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