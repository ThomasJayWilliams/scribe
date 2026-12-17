using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Scribe.Server
{
    public sealed class SeaweedFSClient : IDisposable
    {
        private readonly SeaweedFSOptions _options;
        private readonly HttpClient _http;
        private readonly bool _ownsHttp;

        public SeaweedFSClient(SeaweedFSOptions options)
            : this(options, CreateDefaultHttpClient(), ownsHttp: true)
        {
        }

        /// <summary>Test seam — inject a handler-backed <see cref="HttpClient"/> (mock weed/filer).</summary>
        public SeaweedFSClient(SeaweedFSOptions options, HttpClient http)
            : this(options, http, ownsHttp: false)
        {
        }

        private SeaweedFSClient(SeaweedFSOptions options, HttpClient http, bool ownsHttp)
        {
            _options = options;
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _ownsHttp = ownsHttp;
        }

        private static HttpClient CreateDefaultHttpClient() =>
            new(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            {
                // Large asset puts / reads; avoid forever-hung sockets on a wedged filer.
                Timeout = TimeSpan.FromMinutes(30)
            };

        public async Task<int> GetFileCountAsync(string dirName, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = dirName
            };

            var request = new HttpRequestMessage
            {
                RequestUri = uriBuilder.Uri
            };

            request.Headers.Add("Accept", "application/json");

            try
            {
                using var response = await _http.SendAsync(request, cancellationToken);

                if (response is null ||
                    response.Content is null)
                {
                    throw new ServerException(
                        ErrorCode.SeaweedFilerUnavailable,
                        "Seaweed Filer did not return a directory listing.",
                        StatusCodes.Status503ServiceUnavailable);
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return 0;
                }

                if (!response.IsSuccessStatusCode)
                {
                    throw new ServerException(
                        ErrorCode.SeaweedFilerUnavailable,
                        "Seaweed Filer is unavailable. Check that the Filer is running.",
                        StatusCodes.Status503ServiceUnavailable);
                }

                await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(contentStream, cancellationToken: cancellationToken);

                var entries = document.RootElement.GetProperty("Entries");

                if (entries.ValueKind == JsonValueKind.Null)
                {
                    return 0;
                }

                return entries.ValueKind == JsonValueKind.Array
                    ? entries.GetArrayLength()
                    : 0;
            }
            catch (ServerException)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new ServerException(
                    ErrorCode.SeaweedFilerUnavailable,
                    "Seaweed Filer is down or unreachable.",
                    StatusCodes.Status503ServiceUnavailable);
            }
        }

        public async Task UploadAsync(Stream content, string storageKey, CancellationToken token)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = storageKey
            };

            try
            {
                using var streamContent = new StreamContent(content);

                streamContent.Headers.ContentType = MediaTypeHeaderValue
                    .Parse("application/octet-stream");

                using var result = await _http.PutAsync(uriBuilder.Uri, streamContent, token);

                if (result.StatusCode != HttpStatusCode.Created)
                {
                    throw new ServerException(
                        ErrorCode.SeaweedFilerUnavailable,
                        "Seaweed Filer rejected the upload. Check that the Filer is running.",
                        StatusCodes.Status503ServiceUnavailable);
                }
            }
            catch (Exception ex)
            {
                try
                {
                    _ = await DeleteAsync(storageKey, token);
                }
                catch
                {
                    // Best-effort cleanup after a failed put.
                }

                if (ex is ServerException || ex is OperationCanceledException)
                {
                    throw;
                }

                throw new ServerException(
                    ErrorCode.SeaweedFilerUnavailable,
                    "Seaweed Filer is down or unreachable.",
                    StatusCodes.Status503ServiceUnavailable);
            }
        }

        public async Task UploadBatchAsync(IDictionary<string, byte[]> content,
            string dirName, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = dirName + "/"
            };

            try
            {
                using var multipartFormContent = new MultipartFormDataContent();

                foreach (var file in content)
                {
                    var byteContent = new ByteArrayContent(file.Value);

                    byteContent.Headers.ContentType = MediaTypeHeaderValue
                        .Parse("application/octet-stream");
                    multipartFormContent.Add(byteContent, "file", file.Key);
                }

                using var result = await _http.PostAsync(uriBuilder.Uri, multipartFormContent, cancellationToken);

                if (!result.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Failed to upload. {await result.Content.ReadAsStringAsync(cancellationToken)}");
                }
            }
            catch
            {
                _ = await DeleteBatchAsync(dirName, cancellationToken);
            }
        }

        public async Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = storageKey
            };

            using var response = await _http.DeleteAsync(uriBuilder.Uri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return true;
            }

            return response.IsSuccessStatusCode;
        }

        public async Task<bool> DeleteBatchAsync(string dirName, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = dirName
            };

            using var response = await _http.DeleteAsync(
                uriBuilder.Uri + "/?recursive=true&ignoreRecursiveError=true", cancellationToken);

            return response.IsSuccessStatusCode;
        }

        public async Task<byte[]> ReadAsync(string storageKey, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.Host)
            {
                Port = _options.FilerPort,
                Path = storageKey
            };

            using var response = await _http.GetAsync(
                uriBuilder.Uri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode != HttpStatusCode.OK ||
                response.Content is null)
            {
                throw new InvalidOperationException("File not found.");
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        public void Dispose()
        {
            if (_ownsHttp)
            {
                _http.Dispose();
            }
        }
    }
}