namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Stops the host if the browser session owner stops heartbeating (tab crash / missed unload).
    /// </summary>
    public sealed class LocalSessionWatchdog : BackgroundService
    {
        private readonly LocalSessionGate _gate;
        private readonly ILogger<LocalSessionWatchdog> _logger;

        public LocalSessionWatchdog(LocalSessionGate gate, ILogger<LocalSessionWatchdog> logger)
        {
            _gate = gate;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _gate.CheckHeartbeatTimeout();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Session watchdog tick failed.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
