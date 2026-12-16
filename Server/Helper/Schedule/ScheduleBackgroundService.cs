namespace CinemaMS.Helper.Schedule
{
    /// <summary>
    /// At startup, fills any empty venue-days in the window (catch-up after the app was asleep).
    /// Then, every day at 00:00 (server local time), fills the new last day of the window.
    /// </summary>
    public class ScheduleBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ScheduleBackgroundService> _logger;
        private readonly int _days;

        public ScheduleBackgroundService(
            IServiceScopeFactory scopeFactory,
            ILogger<ScheduleBackgroundService> logger,
            IConfiguration configuration)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _days = configuration.GetValue("Schedule:Days", ScheduleGenerator.DefaultDays);
        }


        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await RunOnceAsync("startup", stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                DateTime now = DateTime.Now;
                DateTime nextMidnight = now.Date.AddDays(1);
                try
                {
                    await Task.Delay(nextMidnight - now, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                await RunOnceAsync("midnight", stoppingToken);
            }
        }

        private async Task RunOnceAsync(string reason, CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var generator = scope.ServiceProvider.GetRequiredService<ScheduleGenerator>();
                int created = await generator.FillMissingAsync(ScheduleGenerator.FirstDay, _days, stoppingToken);
                _logger.LogInformation("Schedule ({Reason}): created {Count} sessions for empty venue-days in the next {Days} days.",
                    reason, created, _days);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // App is shutting down.
            }
            catch (Exception ex)
            {
                // Never let a scheduling failure stop the app; the next run tries again.
                _logger.LogError(ex, "Schedule ({Reason}): generating sessions failed.", reason);
            }
        }
    }
}
