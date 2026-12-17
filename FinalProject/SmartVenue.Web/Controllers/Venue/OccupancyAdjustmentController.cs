
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Policy = Policies.VenueStaff)]
    public class OccupancyAdjustmentController : Controller
    {
        private readonly IOccupancyService _adjustmentService;
        private readonly IVisitService _visitService;

        public OccupancyAdjustmentController(
            IOccupancyService adjustmentService,
            IVisitService visitService)
        {
            _adjustmentService = adjustmentService;
            _visitService = visitService;
        }

        [HttpGet]
        public async Task<IActionResult> Create(int venueId)
        {
            if (venueId <= 0)
                return BadRequest();

            try
            {
                ViewBag.ActiveVisits = await _visitService.GetActiveVisitsByVenueAsync(venueId);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }

            return View(new AdjustOccupancyDto { VenueId = venueId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdjustOccupancyDto dto)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ActiveVisits = await _visitService.GetActiveVisitsByVenueAsync(dto.VenueId);
                return View(dto);
            }

            try
            {
                await _adjustmentService.AdjustOccupancyAsync(dto);

                TempData["SuccessMessage"] = "Occupancy adjusted successfully.";

                return RedirectToAction(
                    "Create",
                    "OccupancyAdjustment",
                    new { venueId = dto.VenueId });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                ViewBag.ActiveVisits = await _visitService.GetActiveVisitsByVenueAsync(dto.VenueId);
                return View(dto);
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                ViewBag.ActiveVisits = await _visitService.GetActiveVisitsByVenueAsync(dto.VenueId);
                return View(dto);
            }
        }
    }
}
