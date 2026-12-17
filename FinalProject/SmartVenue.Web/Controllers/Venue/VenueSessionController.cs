using System;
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
    public class VenueSessionController : Controller
    {
        private readonly IVenueSessionService _sessionService;
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueManagementService _venueManagementService;
        private readonly ICurrentUserService _currentUser;

        public VenueSessionController(
            IVenueSessionService sessionService,
            IVenueCatalogService catalogService,
            IVenueManagementService venueManagementService,
            ICurrentUserService currentUser)
        {
            _sessionService = sessionService;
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

        // GET: /VenueSession/Index
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var sessions = await _sessionService.GetVenueSessionsAsync(venue!.Id);
            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);
            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(venue.Id, 7);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.Offerings = offerings;
            ViewBag.Occurrences = occurrences;

            return View(sessions);
        }

        // POST: /VenueSession/Create (From New Session modal)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueSessionDto dto)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please complete the session form with valid data.";
                return RedirectToAction(nameof(Index), new { venueId = venue!.Id });
            }

            dto.VenueId = venue!.Id;
            var created = await _sessionService.CreateVenueSessionAsync(dto);

            // Automatically generate occurrences for the upcoming 7 days
            try
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                await _sessionService.CreateSessionOccurrenceAsync(created.Id, today, today.AddDays(7));
                TempData["SuccessMessage"] = $"Session '{created.Name}' created and scheduled for next 7 days!";
            }
            catch (InvalidOperationException ex)
            {
                TempData["SuccessMessage"] = $"Session '{created.Name}' created.";
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }

        // POST: /VenueSession/GenerateOccurrences
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateOccurrences(int sessionId, int venueId, int daysAhead = 7)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var sessions = await _sessionService.GetVenueSessionsAsync(venue!.Id);
            if (!sessions.Any(s => s.Id == sessionId))
                return Forbid();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var endDate = today.AddDays(Math.Max(1, daysAhead));

            try
            {
                var result = await _sessionService.CreateSessionOccurrenceAsync(sessionId, today, endDate);
                TempData["SuccessMessage"] = $"Generated {result.Count} session occurrences!";
            }
            catch (InvalidOperationException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }

        // POST: /VenueSession/AddTicketType
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddTicketType(CreateSessionTicketTypeDto dto, int venueId)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var sessions = await _sessionService.GetVenueSessionsAsync(venue!.Id);
            if (!sessions.Any(s => s.Id == dto.VenueSessionId))
                return Forbid();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Invalid ticket type details.";
                return RedirectToAction(nameof(Index), new { venueId = venue.Id });
            }

            await _sessionService.AddSessionTicketTypeAsync(dto);
            TempData["SuccessMessage"] = $"Ticket type '{dto.Name}' added successfully!";
            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }

        // POST: /VenueSession/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int venueId)
        {
            var (venue, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            var sessions = await _sessionService.GetVenueSessionsAsync(venue!.Id);
            if (!sessions.Any(s => s.Id == id))
                return Forbid();

            await _sessionService.DeleteVenueSessionAsync(id);
            TempData["SuccessMessage"] = "Session deleted successfully.";
            return RedirectToAction(nameof(Index), new { venueId = venue.Id });
        }
    }
}
