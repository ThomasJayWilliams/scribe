using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Ring buffer of Information+ startup lines for the boot / loading UI.
    /// Debug/Trace are never stored.
    /// </summary>
    public sealed class StartupLogBuffer
    {
        public static StartupLogBuffer Shared { get; } = new();

        private const int Capacity = 400;
        private readonly object _lock = new();
        private readonly Queue<Entry> _entries = new();
        private long _nextSeq = 1;

        public void Write(LogLevel level, string category, string message)
        {
            if (level is < LogLevel.Information or LogLevel.None)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            // Drop noisy framework chatter; keep app / Seaweed / hosting Info lines.
            if (IsNoisyCategory(category) && level == LogLevel.Information)
            {
                return;
            }

            var shortCategory = ShortenCategory(category);
            lock (_lock)
            {
                _entries.Enqueue(new Entry(_nextSeq++, DateTime.UtcNow, level, shortCategory, message.Trim()));
                while (_entries.Count > Capacity)
                {
                    _entries.Dequeue();
                }
            }
        }

        public void Info(string category, string message) => Write(LogLevel.Information, category, message);

        public IReadOnlyList<Entry> Snapshot(long afterSeq)
        {
            lock (_lock)
            {
                return _entries.Where(e => e.Seq > afterSeq).ToArray();
            }
        }

        public string ToJson(long afterSeq)
        {
            var lines = Snapshot(afterSeq);
            var payload = new
            {
                after = lines.Count == 0 ? afterSeq : lines[^1].Seq,
                lines = lines.Select(e => new
                {
                    seq = e.Seq,
                    t = e.Utc.ToString("HH:mm:ss"),
                    level = e.Level.ToString(),
                    cat = e.Category,
                    msg = e.Message
                })
            };
            return JsonSerializer.Serialize(payload);
        }

        private static bool IsNoisyCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
            {
                return false;
            }

            return category.StartsWith("Microsoft.AspNetCore.Hosting", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.AspNetCore.Routing", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.AspNetCore.Static", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.AspNetCore.Mvc", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.AspNetCore.Server.Kestrel.Transport", StringComparison.Ordinal)
                || category.StartsWith("Microsoft.Hosting.Lifetime", StringComparison.Ordinal)
                || category.StartsWith("System.Net.Http.HttpClient", StringComparison.Ordinal);
        }

        private static string ShortenCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
            {
                return "app";
            }

            var last = category.LastIndexOf('.');
            return last >= 0 && last < category.Length - 1 ? category[(last + 1)..] : category;
        }

        public readonly record struct Entry(long Seq, DateTime Utc, LogLevel Level, string Category, string Message);
    }

    public sealed class StartupLogLoggerProvider : ILoggerProvider
    {
        private readonly StartupLogBuffer _buffer;

        public StartupLogLoggerProvider(StartupLogBuffer? buffer = null)
        {
            _buffer = buffer ?? StartupLogBuffer.Shared;
        }

        public ILogger CreateLogger(string categoryName) => new StartupLogLogger(categoryName, _buffer);

        public void Dispose() { }

        private sealed class StartupLogLogger : ILogger
        {
            private readonly string _category;
            private readonly StartupLogBuffer _buffer;

            public StartupLogLogger(string category, StartupLogBuffer buffer)
            {
                _category = category;
                _buffer = buffer;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) =>
                logLevel is >= LogLevel.Information and not LogLevel.None;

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
                if (exception is not null)
                {
                    message = string.IsNullOrEmpty(message)
                        ? exception.GetType().Name + ": " + exception.Message
                        : message + " — " + exception.Message;
                }

                _buffer.Write(logLevel, _category, message);
            }
        }
    }
}
