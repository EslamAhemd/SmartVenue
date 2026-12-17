using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Interfaces;

using Microsoft.AspNetCore.SignalR;
using SmartVenue.Business.Interfaces.Occupancy;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Web.Hubs;

namespace SmartVenue.Web.Services
{
    public class OccupancyNotifier : IOccupancyNotifier
    {
        private readonly IHubContext<OccupancyHub> _hubContext;
        private readonly IOccupancyService _occupancyService;

        private readonly ILogger<OccupancyNotifier> _logger;
        private readonly IAppDbContext _db;

        public OccupancyNotifier(
            ILogger<OccupancyNotifier> logger,
            IAppDbContext db,
            IHubContext<OccupancyHub> hubContext,
            IOccupancyService occupancyService)
        {
            _logger = logger;
            _db = db;
            _hubContext = hubContext;
            _occupancyService = occupancyService;
        }

        public async Task PublishAsync(
            int venueId,
            CancellationToken ct = default)
        {
            // Called after the check-in/out transaction committed: a broadcast failure
            // must not turn a successful operation into an error for the staff member.
            try
            {
                var capacity = await _db.Venues.AsNoTracking()
                    .Where(v => v.Id == venueId)
                    .Select(v => v.TotalCapacity)
                    .FirstOrDefaultAsync();
                var current = await _occupancyService.GetCurrentOccupancyAsync(venueId);

                var occupancy = new
                {
                    VenueId = venueId,
                    CurrentOccupancy = current,
                    TotalCapacity = capacity,
                    OccupancyPercentage = capacity > 0 ? current * 100.0 / capacity : 0,
                    Status = await _occupancyService.GetOccupancyStatusAsync(venueId)
                };

                await _hubContext.Clients
                    .Group($"{OccupancyHub.StaffGroup}_{venueId}")
                    .SendAsync("OccupancyUpdated", occupancy, ct);

                var showExact = await _db.VenuePolicies.AsNoTracking()
                    .Where(p => p.VenueId == venueId)
                    .Select(p => (bool?)p.ShowPublicOccupancy)
                    .FirstOrDefaultAsync() ?? false;

                await _hubContext.Clients
                    .Group($"{OccupancyHub.PublicGroup}_{venueId}")
                    .SendAsync("PublicOccupancyUpdated", new
                    {
                        occupancy.VenueId,
                        occupancy.Status,
                        CurrentOccupancy = showExact ? occupancy.CurrentOccupancy : (int?)null,
                        TotalCapacity = showExact ? occupancy.TotalCapacity : (int?)null
                    }, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not broadcast occupancy for venue {VenueId}.", venueId);
            }
        }
    }
}
