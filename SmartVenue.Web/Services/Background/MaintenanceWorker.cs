using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.WaitingList;

namespace SmartVenue.Web.Services.Background
{
    public class MaintenanceWorker : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<MaintenanceWorker> _logger;

        public MaintenanceWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<MaintenanceWorker> logger)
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
                    var services = scope.ServiceProvider;

                    // Waiting list: expire offers whose time is over, offer the seat to the next customer.
                    var waitingList = services.GetRequiredService<IWaitingListService>();
                    await RunStepAsync("ExpireWaitingListOffers",
                        () => waitingList.ExpireAllStaleOffersAsync(), stoppingToken);


                    var bookings = services.GetRequiredService<IBookingService>();
                    await RunStepAsync("ExpireStaleBookings",
                        () => bookings.ExpireStaleBookingsAsync(), stoppingToken);
                    await RunStepAsync("MarkNoShows",
                        () => bookings.MarkNoShowsAsync(), stoppingToken);
                    var payments = services.GetRequiredService<IPaymentService>();
                    await RunStepAsync("RetryRefunds",
                        () => payments.RetryPendingRefundsAsync(), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Maintenance run failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        // A failing step is logged and the next steps still run.
        private async Task RunStepAsync(
            string name,
            Func<Task> step,
            CancellationToken stoppingToken)
        {
            try
            {
                await step();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Maintenance step {Step} failed.", name);
            }
        }
    }
}
