using System.Net;

namespace Scribe.Server
{
    /// <summary>
    /// In-process Seaweed filer readiness. Once healthy, <see cref="EnsureFilerReadyAsync"/>
    /// stays cheap (no HTTP) for the life of the host — SPA reloads and Server Status polls
    /// must not re-run startup waits.
    /// </summary>
    public sealed class SeaweedReadiness : IDisposable
    {
        private readonly SeaweedFSOptions _options;
        private readonly HttpClient _http;
        private readonly bool _ownsHttp;
        private int _filerReady;

        public SeaweedReadiness(SeaweedFSOptions options)
            : this(options, CreateDefaultHttpClient(), ownsHttp: true)
        {
        }

        /// <summary>Test seam — inject a handler-backed <see cref="HttpClient"/> (mock weed health).</summary>
        public SeaweedReadiness(SeaweedFSOptions options, HttpClient http)
            : this(options, http, ownsHttp: false)
        {
        }

        private SeaweedReadiness(SeaweedFSOptions options, HttpClient http, bool ownsHttp)
        {
            _options = options;
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _ownsHttp = ownsHttp;
        }

        private static HttpClient CreateDefaultHttpClient() =>
            new(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(2)
            })
            {
                Timeout = TimeSpan.FromSeconds(2)
            };

        public bool IsFilerReady => Volatile.Read(ref _filerReady) != 0;

        public void MarkFilerReady()
        {
            Interlocked.Exchange(ref _filerReady, 1);
        }

        /// <summary>
        /// Returns cached readiness when set; otherwise probes Seaweed 4.x <c>/healthz</c>
        /// on the filer port and caches success.
        /// </summary>
        public async Task<bool> EnsureFilerReadyAsync(CancellationToken cancellationToken)
        {
            if (IsFilerReady)
            {
                return true;
            }

            if (await ProbeFilerHealthAsync(cancellationToken))
            {
                MarkFilerReady();
                return true;
            }

            return false;
        }

        private async Task<bool> ProbeFilerHealthAsync(CancellationToken cancellationToken)
        {
            // Prefer healthz (Seaweed 4.56+). Fall back to readyz, then a light filer root GET
            // for older builds that only served directory listings.
            if (await ProbeAsync(SeaweedConstants.HealthRoute, cancellationToken))
            {
                return true;
            }

            if (await ProbeAsync(SeaweedConstants.ReadyRoute, cancellationToken))
            {
                return true;
            }

            // Root listing can be slow on large libraries — keep this last and accept
            // the same status codes the SPA needs for a usable filer.
            return await ProbeAsync("/", cancellationToken, acceptNotFoundOrUnauthorized: true);
        }

        private async Task<bool> ProbeAsync(
            string path,
            CancellationToken cancellationToken,
            bool acceptNotFoundOrUnauthorized = false)
        {
            try
            {
                var uri = new UriBuilder("http", ResolveProbeHost(_options.Host), _options.FilerPort)
                {
                    Path = path.StartsWith('/') ? path : "/" + path
                }.Uri;

                using var response = await _http.GetAsync(uri, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }

                if (acceptNotFoundOrUnauthorized
                    && (response.StatusCode == HttpStatusCode.NotFound
                        || response.StatusCode == HttpStatusCode.Unauthorized))
                {
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// HttpClient on Windows often prefers IPv6 for "localhost"; weed commonly binds IPv4.
        /// Force loopback IPv4 so the probe matches the SPA's working filer URL.
        /// </summary>
        internal static string ResolveProbeHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)
                || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase))
            {
                return "127.0.0.1";
            }

            return host.Trim();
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
