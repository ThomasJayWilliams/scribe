using Polly;
using Polly.Retry;
using System.Net;

namespace ComfyUI.Scribe.Server
{
    public sealed class SeaweedFSServerManager
    {
        private readonly SeaweedFSOptions _options;
        private readonly HttpClient _httpClient;

        public SeaweedFSServerManager(SeaweedFSOptions options)
        {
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

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.FilerPort,
                Path = _options.ModelsDirName + "/",
                Scheme = "http"
            };

            var createModelsDirResponse = await _httpClient.PostAsync(uri.Uri, null, cancellationToken);

            if (createModelsDirResponse is null ||
                (createModelsDirResponse.StatusCode != HttpStatusCode.Created &&
                createModelsDirResponse.StatusCode != HttpStatusCode.Conflict))
            {
                throw new InvalidOperationException("SeaweedFS Filer - faield to create Models dir.");
            }

            uri.Path = _options.AssetsDirName + "/";

            var createAssetsDirResponse = await _httpClient.PostAsync(uri.Uri, null, cancellationToken);

            if (createAssetsDirResponse is null ||
                (createAssetsDirResponse.StatusCode != HttpStatusCode.Created &&
                createAssetsDirResponse.StatusCode != HttpStatusCode.Conflict))
            {
                throw new InvalidOperationException("SeaweedFS Filer - faield to create Assets dir.");
            }
        }

        public async Task<bool> IsMasterRunning(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.MasterPort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline();
            var healthResponse = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.GetAsync(uri.Uri, token);
                }, cancellationToken);

            if (healthResponse is null ||
                healthResponse.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            uri.Path = SeaweedConstants.ReadyRoute;

            var readinessResponse = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.GetAsync(uri.Uri, token);
                }, cancellationToken);

            if (readinessResponse is null ||
                readinessResponse.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            return true;
        }

        public async Task<bool> IsVolumeRunning(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.VolumePort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline();
            var healthResponse = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.GetAsync(uri.Uri, token);
                }, cancellationToken);

            if (healthResponse is null ||
                healthResponse.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            return true;
        }

        public async Task<bool> IsFilerRunning(CancellationToken cancellationToken)
        {
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.FilerPort,
                Path = SeaweedConstants.HealthRoute,
                Scheme = "http"
            };

            var retryPipeline = GetRetryPipepline();
            var healthResponse = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.GetAsync(uri.Uri, token);
                }, cancellationToken);

            if (healthResponse is null ||
                healthResponse.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            uri.Path = SeaweedConstants.ReadyRoute;

            var readinessResponse = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.GetAsync(uri.Uri, token);
                }, cancellationToken);

            if (readinessResponse is null ||
                readinessResponse.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            return true;
        }

        public async Task<bool> IsEndToEndTestsPass(CancellationToken cancellationToken)
        {
            var testFilePath = Path.Combine(_options.ContentRootPath!, "appsettings.json");
            var uri = new UriBuilder
            {
                Host = _options.Host,
                Port = _options.FilerPort,
                Path = "test-dir/appsettings.json",
                Scheme = "http"
            };
            
            // create dir
            var retryPipeline = GetRetryPipepline();
            var createDirectoryResponse = await retryPipeline.ExecuteAsync(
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
            await using (var fileStream = File.OpenRead($@"{testFilePath}"))
            {
                using var fileContent = new StreamContent(fileStream);

                var uploadFileResponse = await retryPipeline.ExecuteAsync(
                    async token =>
                    {
                        return await _httpClient.PutAsync(uri.Uri, fileContent, token);
                    }, cancellationToken);

                if (uploadFileResponse is null ||
                    uploadFileResponse.StatusCode != HttpStatusCode.Created)
                {
                    return false;
                }
            }

            // read file
            var fileBytes = await File.ReadAllBytesAsync($@"{testFilePath}");
            var readFromSeaweedFSResponse = await retryPipeline.ExecuteAsync(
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
            var downloadedFileBytes = await readFromSeaweedFSResponse.Content.ReadAsByteArrayAsync();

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
            var deleteResponse = await retryPipeline.ExecuteAsync(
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

            var deleteDir = await retryPipeline.ExecuteAsync(
                async token =>
                {
                    return await _httpClient.DeleteAsync(uri.Uri, token);
                }, cancellationToken);

            if (deleteResponse is null ||
                deleteResponse.StatusCode != HttpStatusCode.NoContent)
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
                    MaxRetryAttempts = 3,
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