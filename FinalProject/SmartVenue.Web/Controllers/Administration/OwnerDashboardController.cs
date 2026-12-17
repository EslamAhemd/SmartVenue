using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Web.Controllers.Administration
{
    [ApiController]
    [Route("api/owner/dashboard")]
    [Authorize(Roles = AppRoles.VenueOwner + "," + AppRoles.PlatformAdmin)]
    public sealed class OwnerDashboardController : AdminControllerBase
    {
        private readonly IPlatformAdminService _admin;
        private readonly IVenueManagementService _venues;   // Member 1: used for the ownership check

        public OwnerDashboardController(IPlatformAdminService admin, IVenueManagementService venues)
        {
            _admin = admin;
            _venues = venues;
        }

        [HttpGet]
        public Task<IActionResult> Get(
            [FromQuery] int venueId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
            => NotReadyAsync(async () =>
            {
                var venue = await _venues.GetVenueByIdAsync(venueId);
                if (venue is null) return NotFound();

                // Owners see only their own venues; admins see any.
                if (!User.IsInRole(AppRoles.PlatformAdmin))
                {
                    var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
                    if (venue.OwnerId != userId) return Forbid();
                }

                return Ok(await _admin.GetOwnerDashboardAsync(venueId, from, to, ct));
            });
    }
}
