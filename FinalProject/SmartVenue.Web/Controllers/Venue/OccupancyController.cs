
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.Constants;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Policy = Policies.VenueStaff)]
    public class OccupancyController : Controller
    {
        private readonly IOccupancyService _occupancyService;
        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;

        public OccupancyController(
            IOccupancyService occupancyService,
            IAppDbContext db,
            ICurrentUserService currentUser)
        {
            _occupancyService = occupancyService;
            _db = db;
            _currentUser = currentUser;
        }

        [HttpGet]
        public async Task<IActionResult> GetStatus(int venueId)
        {
            if (venueId <= 0)
                return BadRequest("Invalid venue ID.");

            if (!await CanAccessVenueAsync(venueId))
                return Forbid();

            var capacity = await _db.Venues.AsNoTracking()
                .Where(v => v.Id == venueId)
                .Select(v => v.TotalCapacity)
                .FirstOrDefaultAsync();
            var current = await _occupancyService.GetCurrentOccupancyAsync(venueId);

            var result = new
            {
                VenueId = venueId,
                CurrentOccupancy = current,
                TotalCapacity = capacity,
                OccupancyPercentage = capacity > 0 ? current * 100.0 / capacity : 0,
                Status = await _occupancyService.GetOccupancyStatusAsync(venueId)
            };

            return Json(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetPeakHours(
            int venueId,
            DateTime from,
            DateTime to)
        {
            if (venueId <= 0 || from >= to)
                return BadRequest("Invalid parameters.");

            if (!await CanAccessVenueAsync(venueId))
                return Forbid();

            var result = await _occupancyService
                .GetPeakHoursAsync(venueId, from, to);

            return Json(result);
        }

        private async Task<bool> CanAccessVenueAsync(int venueId)
        {
            if (!_currentUser.UserId.HasValue)
                return false;

            var userId = _currentUser.UserId.Value;

            var isOwner = await _db.Venues
                .AsNoTracking()
                .AnyAsync(v =>
                    v.Id == venueId &&
                    v.OwnerId == userId);

            if (isOwner)
                return true;

            return await _db.VenueEmployees
                .AsNoTracking()
                .AnyAsync(e =>
                    e.UserId == userId &&
                    e.VenueId == venueId &&
                    e.IsActive);
        }
    }
}
