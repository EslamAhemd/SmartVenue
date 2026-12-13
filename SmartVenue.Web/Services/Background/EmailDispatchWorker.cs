using SmartVenue.Business.Interfaces.Notifications;

namespace SmartVenue.Web.Services.Background
{
    public class EmailDispatchWorker : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EmailDispatchWorker> _logger;

        public EmailDispatchWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<EmailDispatchWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);

            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var notifications = scope.ServiceProvider
                        .GetRequiredService<INotificationService>();

                    await notifications.DispatchPendingDeliveriesAsync();
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Email dispatch run failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
