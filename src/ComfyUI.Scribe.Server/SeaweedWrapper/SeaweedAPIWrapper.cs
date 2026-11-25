using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Server.Kestrel.Core.Internal.Http;

namespace ConfyUI.Scribe.Server
{
    public sealed record AssignResult
    {
        public int Count { get; set; }
        public string? FId { get; set; }
        public string? URL { get; set; }
        public string? PublicURL { get; set; }
    }

    public sealed record LookupResult
    {
        public sealed record LookupItem
        {
            public string? URL { get; set; }
            public string? PublicURL { get; set; }
        }

        public LookupItem[]? Locations { get; set; }
    }

    public sealed class SeaweedAPIWrapper
    {
        private const string AssignPath = "dir/assign";
        private const string LookupPath = "dir/lookup";
        private const string CollectionQueryName = "collection";
        private const string CountQueryName = "count";
        private const string ReplciationQueryName = "replciation";
        private const string VolumeIdQueryName = "volumeId";

        private readonly string _masterURL;
        private readonly HttpClient _http;

        public SeaweedAPIWrapper(string masterURL)
        {
            _http = new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            })
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            _masterURL = masterURL;
        }

        public async Task<AssignResult> AssignAsync(string collection, CancellationToken token)
        {
            var queryCollection = new QueryBuilder([
                new KeyValuePair<string, string>(CollectionQueryName, collection),
                new KeyValuePair<string, string>(ReplciationQueryName, "000"),
                new KeyValuePair<string, string>(CountQueryName, "1")
            ]);
            var urlBuiler = new UriBuilder("http", _masterURL)
            {
                Path = AssignPath,
                Query = queryCollection.ToString()
            };

            var response = await _http.GetAsync(urlBuiler.Uri, token);

            if (response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Failed to assign. Statud code: {response.StatusCode}.");
            }

            var result = await response.Content
                .ReadFromJsonAsync<AssignResult>(new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }, token);

            if (result is null)
            {
                throw new InvalidOperationException("Failed to deserialize response.");
            }

            if (!IsFid(result.FId))
            {
                throw new InvalidOperationException("Invalid FId");
            }

            return result;
        }

        public async Task UploadAsync(byte[] content, string? contentType,
            AssignResult assigned, CancellationToken token)
        {
            var uriBuilder = new UriBuilder("http", assigned.URL)
            {
                Path = assigned.FId
            };

            using var form = new MultipartFormDataContent();
            var part = new ByteArrayContent(content);

            part.Headers.ContentType = new MediaTypeHeaderValue(SafeMediaType(contentType));
            form.Add(part, "file", "blob");

            try
            {
                var result = await _http.PostAsync(uriBuilder.Uri, form, token);

                if (!result.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Failed to upload. {await result.Content.ReadAsStringAsync()}");
                }
            }
            catch
            {
                _ = await DeleteAsync(assigned.FId!, assigned.URL!, token);
            }
        }

        public async Task<bool> DeleteAsync(string fid, string volumeUrl,
            CancellationToken cancellationToken)
        {
            var uriBuilder = new UriBuilder("http", volumeUrl)
            {
                Path = fid
            };

            using var response = await _http.DeleteAsync(uriBuilder.Uri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return true;
            }

            return response.IsSuccessStatusCode;
        }

        public async Task<LookupResult> LookupAsync(string fid, string collection,
            CancellationToken token)
        {
            var uriBuilder = new UriBuilder("http", _masterURL)
            {
                Path = LookupPath
            };

            var volumeId = fid.Split(',', 2)[0];
            var queryCollection = new QueryBuilder([
                new KeyValuePair<string, string>(VolumeIdQueryName, volumeId),
                new KeyValuePair<string, string>(CollectionQueryName, collection)
            ]);

            uriBuilder.Query = queryCollection.ToString();

            var result = await _http.GetAsync(uriBuilder.Uri, token);

            if (!result.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("Failed to lookup volume.");
            }

            var lookup = await result.Content.ReadFromJsonAsync<LookupResult>(new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }, token);

            if (lookup is null)
            {
                throw new InvalidOperationException("Failed to parse results.");
            }

            return lookup;
        }

        private static bool IsFid(string? fid)
        {
            var pattern = new Regex("^[0-9]+,[0-9a-fA-F]+$",
                RegexOptions.CultureInvariant | RegexOptions.Compiled);

            return fid is not null && pattern.IsMatch(fid);
        }

        private static string SafeMediaType(string? contentType)
        {
            var type = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Split(';', 2)[0].Trim();
            try
            {
                return new MediaTypeHeaderValue(type).MediaType ?? "application/octet-stream";
            }
            catch (FormatException)
            {
                return "application/octet-stream";
            }
        }
    }
}