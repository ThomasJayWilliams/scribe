using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Polly;
using Polly.Retry;

namespace Scribe.Server
{
    public sealed class SeeweadFSHostedService : IHostedService
    {
        private readonly ILogger<SeeweadFSHostedService> _logger;
        private readonly SeaweedFSOptions _options;
        private readonly SeaweedReadiness _readiness;
        private readonly IHostApplicationLifetime _lifetime;
        private Process? _seaweedProcess;
        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttp;
        private readonly Func<string[], Process>? _processStarter;

        public SeeweadFSHostedService(
            ILogger<SeeweadFSHostedService> logger,
            SeaweedFSOptions options,
            SeaweedReadiness readiness,
            IHostApplicationLifetime lifetime)
            : this(logger, options, readiness, lifetime, httpClient: null, processStarter: null)
        {
        }

        /// <summary>Test seam — mock weed HTTP health/e2e and optional process starter.</summary>
        public SeeweadFSHostedService(
            ILogger<SeeweadFSHostedService> logger,
            SeaweedFSOptions options,
            SeaweedReadiness readiness,
            IHostApplicationLifetime lifetime,
            HttpClient? httpClient,
            Func<string[], Process>? processStarter = null)
        {
            _logger = logger;
            _options = options;
            _readiness = readiness;
            _lifetime = lifetime;
            _processStarter = processStarter;
            if (httpClient is null)
            {
                _ownsHttp = true;
                _httpClient = new HttpClient(new SocketsHttpHandler
                {
                    AutomaticDecompression = DecompressionMethods.None,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5)
                })
                {
                    Timeout = Timeout.InfiniteTimeSpan
                };
            }
            else
            {
                _ownsHttp = false;
                _httpClient = httpClient;
            }
        }

        /// <summary>Runs the Seaweed boot sequence synchronously for unit tests.</summary>
        internal Task RunStartupCoreForTestsAsync(CancellationToken cancellationToken)
            => StartSeaweedCoreAsync(cancellationToken);

        private string WeedWorkingDirectory => _options.ResolveWeedWorkingDirectory();

        private string DataDirectory => _options.ResolveDataDirectory();

        private string ProcessRegistryFilePath => _options.ResolveProcessRegistryPath();

        public Task StartAsync(CancellationToken cancellationToken)
        {
            // Do not block host/Kestrel startup — desktop boot UI and /api/ready need the
            // app port accepting immediately. Seaweed readiness is polled via /api/ready.
            _logger.LogInformation("SeaweedFS startup scheduled (non-blocking).");
            _ = Task.Run(() => StartSeaweedCoreAsync(cancellationToken), CancellationToken.None);
            return Task.CompletedTask;
        }

        private async Task StartSeaweedCoreAsync(CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("Checking for an existing SeaweedFS process…");
                if (await IsMasterRunning(cancellationToken, true))
                {
                    AdoptOwnedProcesses();

                    // Already-up Seaweed: health probes are enough. Do not re-run the
                    // upload/download e2e (that was the redundant boot wait on relaunch).
                    if (await IsVolumeRunning(cancellationToken) &&
                        await IsFilerRunning(cancellationToken))
                    {
                        _readiness.MarkFilerReady();
                        _logger.LogInformation("SeaweedFS is already running on this computer.");
                        return;
                    }

                    throw new InvalidOperationException("SeaweedFS is not running properly.");
                }

                if (!File.Exists(Path.Combine(WeedWorkingDirectory, _options.WeedExecutableName)))
                {
                    throw new InvalidOperationException("SeaweedFS is not running properly.");
                }

                _logger.LogInformation("Starting SeaweedFS weed.exe…");
                Directory.CreateDirectory(DataDirectory);
                SeaweedRaftLoopbackMigration.ResetIfMembershipIsNotLoopback(
                    DataDirectory,
                    _options.MasterPort,
                    _logger);

                _seaweedProcess = StartProcess(
                    SeaweedRaftLoopbackMigration.BuildWeedStartArguments(DataDirectory));

                if (!await IsMasterRunning(cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS master did not start.");
                    StopOwned();
                    throw new InvalidOperationException("Failed to start SeaweedFS master.");
                }

                _logger.LogInformation("SeaweedFS master is up.");

                if (!await IsVolumeRunning(cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS volume did not start.");
                    StopOwned();
                    throw new InvalidOperationException("Failed to start SeaweedFS volume.");
                }

                _logger.LogInformation("SeaweedFS volume is up.");

                if (!await IsFilerRunning(cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS filer did not start.");
                    StopOwned();
                    throw new InvalidOperationException("Failed to start SeaweedFS filer.");
                }

                _logger.LogInformation("SeaweedFS filer is up.");
                // Unblock /api/ready as soon as filer healthz/readyz pass — do not make
                // boot/SPA wait on the optional e2e round-trip.
                _readiness.MarkFilerReady();

                if (!await IsEndToEndTestsPass(cancellationToken))
                {
                    _logger.LogWarning("End-to-end tests on SeaweedFS failed.");
                    StopOwned();
                    throw new InvalidOperationException("Failed to start SeaweedFS.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(ProcessRegistryFilePath)!);
                await File.WriteAllTextAsync(
                    ProcessRegistryFilePath,
                    "{\"seaweedId\":" + _seaweedProcess.Id.ToString(CultureInfo.InvariantCulture) + "}",
                    cancellationToken);
                _logger.LogInformation("SeaweedFS is ready (data at {DataDir}).", DataDirectory);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                StopOwned();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "SeaweedFS did not start; stopping the host.");
                StopOwned();
                try
                {
                    _lifetime.StopApplication();
                }
                catch (Exception stopEx)
                {
                    _logger.LogError(stopEx, "Failed to stop host after SeaweedFS startup failure.");
                }
            }
        }

        private Process StartProcess(params string[] arguments)
        {
            if (_processStarter is not null)
            {
                return _processStarter(arguments);
            }

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(WeedWorkingDirectory, _options.WeedExecutableName),
                    WorkingDirectory = WeedWorkingDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            foreach (var argument in arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    _logger.LogInformation("[SeaweedFS] {Output}", e.Data);
                }
            };

            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    _logger.LogWarning("[SeaweedFS] {Error}", e.Data);
                }
            };

            if (!process.Start())
            {
                process.Dispose();
                throw new InvalidOperationException("SeaweedFS did not start.");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            return process;
        }

        private void AdoptOwnedProcesses()
        {
            var registryPath = ProcessRegistryFilePath;

            if (!File.Exists(registryPath))
            {
                return;
            }

            try
            {
                using var document = JsonDocument.Parse(
                    File.ReadAllText(registryPath));

                var seaweedId = document.RootElement.GetProperty("seaweedId").GetInt32();
                var seaweed = Process.GetProcessById(seaweedId);

                if (!seaweed.ProcessName.Contains("weed", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _seaweedProcess = seaweed;
                _logger.LogInformation("Adopted running SeaweedFS process.");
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
            var registryPath = ProcessRegistryFilePath;

            Stop(_seaweedProcess);

            _seaweedProcess = null;

            try
            {
                if (File.Exists(registryPath))
                {
                    File.Delete(registryPath);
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
            if (_ownsHttp)
            {
                _httpClient.Dispose();
            }

            return Task.CompletedTask;
        }

        private async Task<HttpResponseMessage> GetMasterAsync(
            Uri uri,
            CancellationToken cancellationToken,
            bool noRetry)
        {
            if (noRetry)
            {
                return await _httpClient.GetAsync(uri, cancellationToken);
            }

            var retryPipeline = GetRetryPipepline();
            return await retryPipeline.ExecuteAsync(
                async token => await _httpClient.GetAsync(uri, token),
                cancellationToken);
        }

        private async Task<bool> IsMasterRunning(CancellationToken cancellationToken, bool noRetry = false)
        {
            _logger.LogInformation("Testing SeaweedFS master.");

            var uri = new UriBuilder
            {
                Host = SeaweedReadiness.ResolveProbeHost(_options.Host),
                Port = _options.MasterPort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            try
            {
                _logger.LogInformation("SeaweedFS Master - health");
                using var healthResponse = await GetMasterAsync(uri.Uri, cancellationToken, noRetry);
                if (healthResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            uri.Path = SeaweedConstants.ReadyRoute;

            try
            {
                _logger.LogInformation("SeaweedFS Master - readiness");
                using var readinessResponse = await GetMasterAsync(uri.Uri, cancellationToken, noRetry);
                if (readinessResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            uri.Path = SeaweedConstants.ClusterRoute + "/" + SeaweedConstants.StatusRoute;
            _logger.LogInformation("SeaweedFS Master - cluster status");

            try
            {
                using var clusterStatusResponse = await GetMasterAsync(uri.Uri, cancellationToken, noRetry);
                if (clusterStatusResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            uri.Path = SeaweedConstants.ClusterRoute + "/" + SeaweedConstants.HealthRoute;
            _logger.LogInformation("SeaweedFS Master - cluster health");

            try
            {
                using var clusterHealthResponse = await GetMasterAsync(uri.Uri, cancellationToken, noRetry);
                if (clusterHealthResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            _logger.LogInformation("SeaweedFS Master is up and ready.");

            return true;
        }

        private async Task<bool> IsVolumeRunning(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Testing SeaweedFS volume.");

            var uri = new UriBuilder
            {
                Host = SeaweedReadiness.ResolveProbeHost(_options.Host),
                Port = _options.VolumePort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline();

            try
            {
                using var healthResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.GetAsync(uri.Uri, token);
                    }, cancellationToken);

                if (healthResponse is null ||
                    healthResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            _logger.LogInformation("SeaweedFS Volume is up and ready.");

            return true;
        }

        private async Task<bool> IsFilerRunning(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Testing SeaweedFS filer.");

            var uri = new UriBuilder
            {
                Host = SeaweedReadiness.ResolveProbeHost(_options.Host),
                Port = _options.FilerPort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline();

            try
            {
                using var healthResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.GetAsync(uri.Uri, token);
                    }, cancellationToken);

                if (healthResponse is null ||
                    healthResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            uri.Path = SeaweedConstants.ReadyRoute;

            try
            {
                using var readinessResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.GetAsync(uri.Uri, token);
                    }, cancellationToken);

                if (readinessResponse is null ||
                    readinessResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            _logger.LogInformation("SeaweedFS Filer is up and ready.");

            return true;
        }

        private async Task<bool> IsEndToEndTestsPass(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Running end-to-end SeaweedFS tests.");

            try
            {
                var uri = new UriBuilder
                {
                    Host = SeaweedReadiness.ResolveProbeHost(_options.Host),
                    Port = _options.FilerPort,
                    Path = "test-dir/",
                    Scheme = "http"
                };

                // create dir
                var retryPipeline = GetRetryPipepline();
                using var createDirectoryResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.PostAsync(uri.Uri, null, token);
                    }, cancellationToken);

                if (createDirectoryResponse is null ||
                    createDirectoryResponse.StatusCode != HttpStatusCode.Created)
                {
                    return false;
                }

                _logger.LogInformation("SeaweedFS test dir creation - success.");

                // upload file — resolve from content root so tests (and a
                // non-content-root cwd) do not depend on process directory.
                var testFileName = "appsettings.json";
                var testFilePath = Path.Combine(
                    _options.ContentRootPath ?? ProcessDirectory.GetCurrentOrBase(),
                    testFileName);

                uri.Path = testFileName;

                await using (var fileStream = File.OpenRead(testFilePath))
                {
                    using var uploadFileResponse = await retryPipeline.ExecuteAsync(
                        async token =>
                        {
                            using var fileContent = new StreamContent(fileStream);

                            return await _httpClient.PutAsync(uri.Uri, fileContent, token);
                        }, cancellationToken);

                    if (uploadFileResponse is null ||
                        uploadFileResponse.StatusCode != HttpStatusCode.Created)
                    {
                        return false;
                    }
                }

                _logger.LogInformation("SeaweedFS test file upload - success.");

                // read file
                using var readFromSeaweedFSResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.GetAsync(uri.Uri, token);
                    }, cancellationToken);

                if (readFromSeaweedFSResponse is null ||
                    readFromSeaweedFSResponse.StatusCode != HttpStatusCode.OK)
                {
                    return false;
                }

                _logger.LogInformation("SeaweedFS test file read - success.");

                // compare files
                var downloadedFileBytes = await readFromSeaweedFSResponse
                    .Content.ReadAsByteArrayAsync(cancellationToken);
                var fileBytes = await File.ReadAllBytesAsync(testFilePath, cancellationToken);

                if (downloadedFileBytes is null ||
                    downloadedFileBytes.Length != fileBytes.Length)
                {
                    return false;
                }

                if (!fileBytes.SequenceEqual(downloadedFileBytes))
                {
                    return false;
                }

                _logger.LogInformation("SeaweedFS test files comparasion - success.");

                // delete file
                using var deleteResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.DeleteAsync(uri.Uri, token);
                    }, cancellationToken);

                if (deleteResponse is null ||
                    deleteResponse.StatusCode != HttpStatusCode.NoContent)
                {
                    return false;
                }

                _logger.LogInformation("SeaweedFS test file deleteion - success.");

                // delete directory
                uri.Path = "test-dir";

                using var deleteDir = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.DeleteAsync(uri.Uri, token);
                    }, cancellationToken);

                if (deleteDir is null ||
                    deleteDir.StatusCode != HttpStatusCode.NoContent)
                {
                    return false;
                }

                _logger.LogInformation("SeaweedFS test dir deletion - success.");
            }
            catch
            {
                return false;
            }

            return true;
        }

        private static ResiliencePipeline<HttpResponseMessage> GetRetryPipepline()
        {
            return new ResiliencePipelineBuilder<HttpResponseMessage>()
                .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                {
                    MaxRetryAttempts = 10,
                    Delay = TimeSpan.FromMilliseconds(1000),
                    BackoffType = DelayBackoffType.Linear,
                    UseJitter = true,
                    ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                        .Handle<HttpRequestException>()
                        .HandleResult(response =>
                            response.StatusCode != HttpStatusCode.OK &&
                            response.StatusCode != HttpStatusCode.NoContent &&
                            response.StatusCode != HttpStatusCode.Created)
                })
                .Build();
        }
    }
}