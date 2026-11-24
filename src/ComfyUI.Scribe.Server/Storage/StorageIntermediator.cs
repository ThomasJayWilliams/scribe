using System.Net;
using ComfyUI.Scribe.Server.Storage;

namespace ComfyUI.Scribe.Server
{
    public sealed class StorageIntermediator
    {
        private readonly SeaweedOptions _options;
        private readonly HttpClient _httpClient;

        public StorageIntermediator(SeaweedOptions options)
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

        public async Task<bool> IsMasterRunning(CancellationToken cancellationToken)
        {
            var body = await GetTextAsync(
                _options.MasterUrl + StorageConstants.MasterHealthRoute,
                TimeSpan.FromSeconds(2), cancellationToken);

            return body is not null &&
                (body.Contains(
                    StorageConstants.MasterHealthResponse, StringComparison.OrdinalIgnoreCase)
                    || body.Contains(StorageConstants.MasterHealthAltResponse, StringComparison.Ordinal));
        }

        public async Task<bool> IsVolumeRegistered(CancellationToken cancellationToken)
        {
            var body = await GetTextAsync(
                _options.MasterUrl + StorageConstants.VolumeStatusRoute,
                TimeSpan.FromSeconds(2), cancellationToken);

            return body is not null &&
                body.Contains(_options.VolumeAddress, StringComparison.OrdinalIgnoreCase);
        }
        
        private async Task<string?> GetTextAsync(string url, TimeSpan timeout, CancellationToken cancellationToken)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            limit.CancelAfter(timeout);

            try
            {
                using var response = await _httpClient.GetAsync(url, limit.Token);

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                return await response.Content.ReadAsStringAsync(limit.Token);
            }
            catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                return null;
            }
        }
    }
}