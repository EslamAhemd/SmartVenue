using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Roles = AppRoles.VenueOwner)]
    public class VenueOfferingController : Controller
    {
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueManagementService _venueManagementService;
        private readonly ICurrentUserService _currentUser;

        public VenueOfferingController(
            IVenueCatalogService catalogService,
            IVenueManagementService venueManagementService,
            ICurrentUserService currentUser)
        {
            _catalogService = catalogService;
            _venueManagementService = venueManagementService;
            _currentUser = currentUser;
        }

        private async Task<(VenueDetailsDto? Venue, IActionResult? ErrorResult)> ResolveOwnerVenueAsync(int? venueId)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null) return (null, Unauthorized());

            var ownerVenues = await _venueManagementService.GetVenuesByOwnerAsync(ownerId.Value);
            if (ownerVenues.Count == 0)
                return (null, RedirectToAction("Index", "Venue"));

            var targetId = venueId ?? ownerVenues[0].Id;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            if (venue == null) return (null, NotFound());
            if (venue.OwnerId != ownerId.Value) return (null, Forbid());

            return (venue, null);
        }

        // GET: /VenueOffering/Index
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue!.Id);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;

            return View(offerings);
        }

        // POST: /VenueOffering/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueOfferingDto dto)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please fill all required fields correctly.";
                return RedirectToAction(nameof(Index), new { venueId = venue!.Id });
            }

            dto.VenueId = venue!.Id;
            await _catalogService.AddVenueOfferingAsync(dto);
            TempData["SuccessMessage"] = $"Service '{dto.Name}' added successfully!";
            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }

        // POST: /VenueOffering/UpdatePrice
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePrice(int id, int venueId, decimal increment = 10m)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue!.Id);
            var target = offerings.FirstOrDefault(o => o.Id == id);

            if (target != null)
            {
                var updateDto = new UpdateVenueOfferingDto
                {
                    Name = target.Name,
                    Description = target.Description,
                    BasePrice = target.BasePrice + increment,
                    IsActive = target.IsActive
                };

                await _catalogService.UpdateVenueOfferingAsync(id, updateDto);
                TempData["SuccessMessage"] = $"Updated price for '{target.Name}' to {updateDto.BasePrice:N0} EGP";
            }

            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }

        // POST: /VenueOffering/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int venueId)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue!.Id);
            if (!offerings.Any(o => o.Id == id))
                return Forbid();

            await _catalogService.DeleteVenueOfferingAsync(id);
            TempData["SuccessMessage"] = "Service deleted successfully.";
            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }
    }
}
