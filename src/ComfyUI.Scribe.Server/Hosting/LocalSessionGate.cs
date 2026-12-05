using System.Net;

namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Loopback browser-session ownership for <em>explicit</em> shutdown only.
    /// The WinExe host stays up across tab close / reload; Shutdown is intentional.
    /// </summary>
    public sealed class LocalSessionGate
    {
        private readonly IHostApplicationLifetime _lifetime;
        private readonly object _lock = new();
        private string? _ownerId;
        private bool _stopping;

        public LocalSessionGate(IHostApplicationLifetime lifetime)
        {
            _lifetime = lifetime;
            SessionToken = Guid.NewGuid().ToString("N");
        }

        public string SessionToken { get; }

        public static bool IsLoopback(HttpContext http)
        {
            var ip = http.Connection.RemoteIpAddress;
            if (ip is null)
            {
                return false;
            }

            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            return IPAddress.IsLoopback(ip);
        }

        public bool Claim(string sessionToken, string ownerId)
        {
            if (!TokensMatch(sessionToken, ownerId))
            {
                return false;
            }

            lock (_lock)
            {
                if (_stopping)
                {
                    return false;
                }

                _ownerId = ownerId;
            }

            return true;
        }

        public bool Heartbeat(string sessionToken, string ownerId)
        {
            if (!TokensMatch(sessionToken, ownerId))
            {
                return false;
            }

            lock (_lock)
            {
                if (_stopping)
                {
                    return false;
                }

                if (!string.Equals(_ownerId, ownerId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public bool TryShutdown(string sessionToken, string ownerId)
        {
            if (!TokensMatch(sessionToken, ownerId))
            {
                return false;
            }

            lock (_lock)
            {
                if (_stopping)
                {
                    return true;
                }

                if (!string.Equals(_ownerId, ownerId, StringComparison.Ordinal))
                {
                    return false;
                }

                _stopping = true;
            }

            _lifetime.StopApplication();
            return true;
        }

        private bool TokensMatch(string sessionToken, string ownerId)
        {
            return !string.IsNullOrWhiteSpace(sessionToken)
                && !string.IsNullOrWhiteSpace(ownerId)
                && string.Equals(sessionToken, SessionToken, StringComparison.Ordinal);
        }
    }
}
