
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Interfaces;

namespace SmartVenue.Web.Hubs
{
    public class OccupancyHub : Hub
    {
        private readonly IAppDbContext _db;

        public OccupancyHub(IAppDbContext db)
        {
            _db = db;
        }

        public const string StaffGroup = "staff";

        public const string PublicGroup = "public";

        // Anonymous visitors of a venue page: they only ever receive what the venue allows.
        public Task JoinPublicGroup(int venueId)
            => Groups.AddToGroupAsync(Context.ConnectionId, $"{PublicGroup}_{venueId}");

        [Authorize]
        public async Task JoinStaffGroup(int venueId)
        {
            if (venueId <= 0)
                throw new HubException("Invalid venue ID.");

            var userIdValue = Context.User?
                .FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(userIdValue, out var userId))
                throw new HubException("Invalid user.");

            var venue = await _db.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId)
                .Select(v => new
                {
                    v.OwnerId
                })
                .FirstOrDefaultAsync();

            if (venue == null)
                throw new HubException("Venue not found.");

            var isOwner = venue.OwnerId == userId;

            var isActiveEmployee = await _db.VenueEmployees
                .AsNoTracking()
                .AnyAsync(e =>
                    e.UserId == userId &&
                    e.VenueId == venueId &&
                    e.IsActive);

            if (!isOwner && !isActiveEmployee)
                throw new HubException(
                    "You are not authorized to access this venue.");

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"{StaffGroup}_{venueId}");
        }
    }
}
