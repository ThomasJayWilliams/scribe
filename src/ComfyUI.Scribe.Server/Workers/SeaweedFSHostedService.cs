using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Polly;
using Polly.Retry;

namespace ComfyUI.Scribe.Server
{
    public sealed class SeeweadFSHostedService : IHostedService
    {
        private readonly ILogger<SeeweadFSHostedService> _logger;
        private readonly SeaweedFSOptions _options;
        private Process? _seaweedProcess;
        private readonly HttpClient _httpClient;

        public SeeweadFSHostedService(
            ILogger<SeeweadFSHostedService> logger,
            SeaweedFSOptions options)
        {
            _logger = logger;
            _options = options;
            _httpClient = new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (await IsMasterRunning(cancellationToken, 1))
            {
                AdoptOwnedProcesses();

                if (await IsVolumeRunning(cancellationToken) &&
                    await IsFilerRunning(cancellationToken))
                {
                    _logger.LogInformation("SeaweedFS is already running on this computer.");

                    await InitializeAsync(cancellationToken);

                    return;
                }

                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            if (!File.Exists(Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName, _options.WeedExecutableName)))
            {
                throw new InvalidOperationException("SeaweedFS is not running properly.");
            }

            try
            {
                Directory.CreateDirectory(Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName, _options.DataDirName));

                _seaweedProcess = StartProcess(
                    "server",
                    "-filer",
                    "-dir=" + Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName, _options.DataDirName));

                if (!await IsMasterRunning(cancellationToken) ||
                    !await IsVolumeRunning(cancellationToken) ||
                    !await IsFilerRunning(cancellationToken) ||
                    !await IsEndToEndTestsPass(cancellationToken))
                {
                    _logger.LogWarning("SeaweedFS master did not start.");

                    StopOwned();

                    throw new InvalidOperationException("Failed to start SeaweedFS.");
                }

                await InitializeAsync(cancellationToken);

                File.WriteAllText(
                    Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName, _options.ProcessRegistryPath),
                    "{\"seaweedId\":" + _seaweedProcess.Id.ToString(CultureInfo.InvariantCulture) + "}");
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "SeaweedFS did not start. Files stay in the library database.");

                StopOwned();

                throw;
            }
        }

        private Process StartProcess(params string[] arguments)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName, _options.WeedExecutableName),
                    WorkingDirectory = Path.Combine(_options.ContentRootPath!, _options.WeedWorkingDirName),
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

        private async Task InitializeAsync(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.FilerPort,
                Path = _options.AssetsDirName + "/",
                Scheme = "http"
            };

            using var createAssetsDirResponse = await _httpClient.PostAsync(uri.Uri, null, cancellationToken);

            if (createAssetsDirResponse is null ||
                (createAssetsDirResponse.StatusCode != HttpStatusCode.Created &&
                createAssetsDirResponse.StatusCode != HttpStatusCode.Conflict))
            {
                throw new InvalidOperationException("SeaweedFS Filer - faield to create Assets dir.");
            }
        }

        private async Task<bool> IsMasterRunning(CancellationToken cancellationToken, byte retryCount = 3)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.MasterPort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline(retryCount);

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

            return true;
        }

        private async Task<bool> IsVolumeRunning(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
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

            return true;
        }

        private async Task<bool> IsFilerRunning(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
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

            return true;
        }

        private async Task<bool> IsEndToEndTestsPass(CancellationToken cancellationToken)
        {
            try
            {
                var uri = new UriBuilder
                {
                    Host = _options.Host,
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

                // upload file
                var testFilePath = Path.Combine(_options.ContentRootPath!, "appsettings.json");

                uri.Path = testFilePath;

                await using (var fileStream = File.OpenRead($@"{testFilePath}"))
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

                // compare files
                var downloadedFileBytes = await readFromSeaweedFSResponse
                    .Content.ReadAsByteArrayAsync();
                var fileBytes = await File.ReadAllBytesAsync($@"{testFilePath}");

                if (downloadedFileBytes is null ||
                    downloadedFileBytes.Length != fileBytes.Length)
                {
                    return false;
                }

                if (!fileBytes.SequenceEqual(downloadedFileBytes))
                {
                    return false;
                }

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
            }
            catch
            {
                return false;
            }

            return true;
        }

        private static ResiliencePipeline<HttpResponseMessage> GetRetryPipepline(byte retryCount = 3)
        {
            return new ResiliencePipelineBuilder<HttpResponseMessage>()
                .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                {
                    MaxRetryAttempts = retryCount,
                    Delay = TimeSpan.FromMilliseconds(500),
                    BackoffType = DelayBackoffType.Exponential,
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