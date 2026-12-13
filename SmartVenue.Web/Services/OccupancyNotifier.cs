
using Microsoft.AspNetCore.SignalR;
using SmartVenue.Business.Interfaces.Occupancy;
using SmartVenue.Web.Hubs;

namespace SmartVenue.Web.Services
{
    public class OccupancyNotifier : IOccupancyNotifier
    {
        private readonly IHubContext<OccupancyHub> _hubContext;
        private readonly IOccupancyService _occupancyService;

        public OccupancyNotifier(
            IHubContext<OccupancyHub> hubContext,
            IOccupancyService occupancyService)
        {
            _hubContext = hubContext;
            _occupancyService = occupancyService;
        }

        public async Task PublishAsync(
            int venueId,
            CancellationToken ct = default)
        {
            var occupancy = await _occupancyService
                .GetOccupancyStatusAsync(venueId, ct);

            await _hubContext.Clients
                .Group($"{OccupancyHub.StaffGroup}_{venueId}")
                .SendAsync("OccupancyUpdated", occupancy, ct);
        }
    }
}
