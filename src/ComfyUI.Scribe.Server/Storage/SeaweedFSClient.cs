using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using ComfyUI.Scribe.Server;
using Microsoft.AspNetCore.Http.Extensions;

namespace ConfyUI.Scribe.Server
{
    public sealed class SeaweedFSClient
    {
        private readonly SeaweedFSOptions _options;
        private readonly HttpClient _http;

        public SeaweedFSClient(SeaweedFSOptions options)
        {
            _http = new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            _options = options;
        }

        public async Task UploadAsync(byte[] content, string storageKey, CancellationToken token)
        {
            var uriBuilder = new UriBuilder("http", _options.FilerUrl)
            {
                Path = storageKey
            };

            try
            {
                var byteContent = new ByteArrayContent(content);

                byteContent.Headers.ContentType = MediaTypeHeaderValue
                    .Parse("application/octet-stream");

                var result = await _http.PutAsync(uriBuilder.Uri, new ByteArrayContent(content), token);

                if (result.StatusCode != HttpStatusCode.Created)
                {
                    throw new InvalidOperationException(
                        $"Failed to upload. {await result.Content.ReadAsStringAsync()}");
                }
            }
            catch
            {
                _ = await DeleteAsync(storageKey, token);
            }
        }

        public async Task UploadBatchAsync(IDictionary<string, byte[]> content,
            string dirName, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.FilerUrl)
            {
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

                var result = await _http.PostAsync(uriBuilder.Uri, multipartFormContent, cancellationToken);

                if (!result.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Failed to upload. {await result.Content.ReadAsStringAsync()}");
                }
            }
            catch
            {
                _ = await DeleteBatchAsync(dirName, cancellationToken);
            }
        }

        public async Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.FilerUrl)
            {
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
            var uriBuilder = new UriBuilder("http", _options.FilerUrl)
            {
                Path = dirName
            };

            using var response = await _http.DeleteAsync(
                uriBuilder.Uri + "/?recursive=true&ignoreRecursiveError=true", cancellationToken);

            return response.IsSuccessStatusCode;
        }

        public async Task<byte[]> ReadAsync(string storageKey, CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", _options.FilerUrl)
            {
                Path = storageKey
            };

            using var response = await _http.GetAsync(uriBuilder.Uri, cancellationToken);

            if (response is null ||
                response.StatusCode != HttpStatusCode.OK ||
                response.Content is null)
            {
                throw new InvalidOperationException("File not found.");
            }

            return await response.Content.ReadAsByteArrayAsync();
        }
    }
}