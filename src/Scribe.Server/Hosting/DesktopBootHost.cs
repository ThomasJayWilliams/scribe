using System.Diagnostics;
using System.Net;
using System.Text;

namespace Scribe.Server
{
    /// <summary>
    /// Pre-Kestrel loopback listener that paints the loading tab immediately,
    /// then hands off to the main app once /api/ready responds.
    /// </summary>
    public sealed class DesktopBootHost : IDisposable
    {
        // Chrome/Edge block 5060/5061 (SIP/SIPS) with ERR_UNSAFE_PORT — never use those.
        public const int BootPort = 18765;
        public const string DefaultAppUrl = "http://localhost:5062";

        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly byte[] _bootBytes;
        private readonly byte[]? _logoBytes;
        private readonly byte[]? _iconBytes;
        private Task? _serveTask;
        private bool _disposed;

        private DesktopBootHost(byte[] bootBytes, byte[]? logoBytes, byte[]? iconBytes)
        {
            _bootBytes = bootBytes;
            _logoBytes = logoBytes;
            _iconBytes = iconBytes;
        }

        public string BootUrl { get; private set; } = $"http://127.0.0.1:{BootPort}/";

        public static DesktopBootHost? TryStart(string contentRoot, string appUrl, ILogger? logger = null)
        {
            appUrl = (appUrl ?? DefaultAppUrl).TrimEnd('/');
            var bootHtml = ResolveBootHtml(contentRoot);
            if (bootHtml is null)
            {
                logger?.LogWarning("Desktop boot HTML was not found under {ContentRoot}.", contentRoot);
                return null;
            }

            var logoPath = Path.Combine(contentRoot, "wwwroot", "images", "scribe-logo.png");
            var faviconPath = Path.Combine(contentRoot, "wwwroot", "favicon.ico");
            var bootBytes = File.ReadAllBytes(bootHtml);
            var logoBytes = File.Exists(logoPath) ? File.ReadAllBytes(logoPath) : null;
            var iconBytes = File.Exists(faviconPath) ? File.ReadAllBytes(faviconPath) : null;

            var host = new DesktopBootHost(bootBytes, logoBytes, iconBytes);
            var prefix = $"http://127.0.0.1:{BootPort}/";
            host.BootUrl = prefix + "?app=" + Uri.EscapeDataString(appUrl);
            host._listener.Prefixes.Add(prefix);

            try
            {
                host._listener.Start();
            }
            catch (HttpListenerException ex)
            {
                logger?.LogWarning(ex, "Could not bind desktop boot listener on {Prefix}.", prefix);
                host.Dispose();
                return null;
            }

            host._serveTask = Task.Run(() => host.ServeAsync(host._cts.Token));
            return host;
        }

        public static void OpenBrowser(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch
            {
                if (OperatingSystem.IsWindows())
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                        Arguments = "/c start \"\" \"" + url + "\"",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                else if (OperatingSystem.IsMacOS())
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "/usr/bin/open",
                        Arguments = url,
                        UseShellExecute = false
                    });
                }
                else
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "/usr/bin/xdg-open",
                        Arguments = url,
                        UseShellExecute = false
                    });
                }
            }
        }

        public static bool IsAppAlreadyUp(string appUrl)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            return IsAppAlreadyUp(appUrl, http);
        }

        /// <summary>Test seam — inject a handler-backed client.</summary>
        public static bool IsAppAlreadyUp(string appUrl, HttpClient http)
        {
            try
            {
                using var response = http.GetAsync(appUrl.TrimEnd('/') + "/api/ready").GetAwaiter().GetResult();
                return (int)response.StatusCode is >= 200 and < 500;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Expose boot HTML resolution for tests.</summary>
        internal static string? ResolveBootHtmlForTests(string contentRoot)
            => ResolveBootHtml(contentRoot);

        private async Task ServeAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested && _listener.IsListening)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await _listener.GetContextAsync().WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    break;
                }

                _ = Task.Run(() => WriteResponse(ctx), CancellationToken.None);
            }
        }

        private void WriteResponse(HttpListenerContext ctx)
        {
            try
            {
                var path = ctx.Request.Url?.AbsolutePath.TrimEnd('/').ToLowerInvariant() ?? "/";
                if (string.IsNullOrWhiteSpace(path))
                {
                    path = "/";
                }

                if (path is "/api/boot-logs")
                {
                    WriteBootLogs(ctx);
                    return;
                }

                byte[] bytes = _bootBytes;
                var contentType = "text/html; charset=utf-8";
                if (path is "/logo.png" && _logoBytes is not null)
                {
                    bytes = _logoBytes;
                    contentType = "image/png";
                }
                else if (path is "/favicon.ico" && _iconBytes is not null)
                {
                    bytes = _iconBytes;
                    contentType = "image/x-icon";
                }
                else if (path is not "/" and not "/index.html" and not "/scribe-boot.html")
                {
                    ctx.Response.StatusCode = 404;
                    ctx.Response.Close();
                    return;
                }

                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = contentType;
                ctx.Response.Headers["Cache-Control"] = "no-store";
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.Abort(); } catch { /* ignore */ }
            }
        }

        private static void WriteBootLogs(HttpListenerContext ctx)
        {
            long after = 0;
            var query = ctx.Request.Url?.Query;
            if (!string.IsNullOrEmpty(query))
            {
                var qs = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in qs)
                {
                    var eq = part.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    var key = Uri.UnescapeDataString(part[..eq]);
                    if (key.Equals("after", StringComparison.OrdinalIgnoreCase)
                        && long.TryParse(Uri.UnescapeDataString(part[(eq + 1)..]), out var parsed))
                    {
                        after = parsed;
                    }
                }
            }

            var json = StartupLogBuffer.Shared.ToJson(after);
            var bytes = Encoding.UTF8.GetBytes(json);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.Close();
        }

        private static string? ResolveBootHtml(string contentRoot)
        {
            var candidates = new[]
            {
                Path.Combine(contentRoot, "Boot", "scribe-boot.html"),
                Path.Combine(contentRoot, "scribe-boot.html"),
                Path.Combine(AppContext.BaseDirectory, "Boot", "scribe-boot.html"),
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try { _cts.Cancel(); } catch { /* ignore */ }
            try { _listener.Stop(); } catch { /* ignore */ }
            try { _listener.Close(); } catch { /* ignore */ }
            // Token already cancelled above; None lets the timeout apply during dispose.
            try { _serveTask?.Wait(TimeSpan.FromSeconds(2), CancellationToken.None); } catch { /* ignore */ }
            _cts.Dispose();
        }
    }

    /// <summary>
    /// Minimal file logger so WinExe (no console) still leaves diagnosable startup logs.
    /// </summary>
    public sealed class SimpleFileLoggerProvider : ILoggerProvider
    {
        private const long MaxBytes = 5L * 1024 * 1024;
        private const int KeptRotated = 2;

        private readonly string _path;
        private readonly object _lock = new();

        public SimpleFileLoggerProvider(string path)
        {
            _path = path;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        }

        public ILogger CreateLogger(string categoryName) => new SimpleFileLogger(categoryName, this);

        public void Dispose() { }

        internal void Write(string line)
        {
            lock (_lock)
            {
                try
                {
                    RotateIfNeeded_NoLock();
                    File.AppendAllText(_path, line + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException)
                {
                    // Best-effort desktop diagnostics — never throw from logging.
                }
            }
        }

        private void RotateIfNeeded_NoLock()
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var info = new FileInfo(_path);
            if (info.Length < MaxBytes)
            {
                return;
            }

            // scribe.log → scribe.log.1 → scribe.log.2 (drop oldest).
            var oldest = _path + "." + KeptRotated;
            if (File.Exists(oldest))
            {
                File.Delete(oldest);
            }

            for (var i = KeptRotated - 1; i >= 1; i--)
            {
                var from = _path + "." + i;
                var to = _path + "." + (i + 1);
                if (File.Exists(from))
                {
                    File.Move(from, to, overwrite: true);
                }
            }

            File.Move(_path, _path + ".1", overwrite: true);
        }

        private sealed class SimpleFileLogger : ILogger
        {
            private readonly string _category;
            private readonly SimpleFileLoggerProvider _provider;

            public SimpleFileLogger(string category, SimpleFileLoggerProvider provider)
            {
                _category = category;
                _provider = provider;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                {
                    return;
                }

                var message = formatter(state, exception);
                var line = $"{DateTime.UtcNow:O} [{logLevel}] {_category}: {message}";
                if (exception is not null)
                {
                    line += Environment.NewLine + exception;
                }

                _provider.Write(line);
            }
        }
    }
}
