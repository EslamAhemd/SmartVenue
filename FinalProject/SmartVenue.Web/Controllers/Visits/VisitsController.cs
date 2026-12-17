using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Web.ViewModels.Visits;

namespace SmartVenue.Web.Controllers.Visits
{
    [Authorize]
    public class VisitsController : Controller
    {
        private readonly IVisitService _visitService;

        private readonly IVenueEmployeeService _employees;
        private readonly ICurrentUserService _currentUser;

        public VisitsController(IVisitService visitService, IVenueEmployeeService employees, ICurrentUserService currentUser)
        {
            _visitService = visitService;
            _employees = employees;
            _currentUser = currentUser;
        }

        // GET: /Visits/Index?venueId=1

        [HttpGet]
        public async Task<IActionResult> Index(int venueId)
        {
            // The menu link has no venue: use the employee's own venue.
            if (venueId <= 0 && _currentUser.UserId is int uid)
                venueId = (await _employees.GetEmployeeVenueIdsAsync(uid)).FirstOrDefault();

            if (venueId <= 0)
                return BadRequest("Invalid venue ID.");

            try
            {
                var visits = await _visitService
                    .GetActiveVisitsByVenueAsync(venueId);

                var occupancy = await _visitService
                    .GetCurrentOccupancyAsync(venueId);

                var capacity = await _visitService
                    .GetVenueCapacityAsync(venueId);

                var model = new VisitDashboardViewModel
                {
                    VenueId = venueId,
                    CurrentOccupancy = occupancy,
                    TotalCapacity = capacity,
                    ActiveVisits = visits
                };

                return View(model);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }


        // GET: /Visits/CheckIn?venueId=1
        [HttpGet]
        public async Task<IActionResult> CheckIn(int venueId)
        {
            if (venueId <= 0)
                return BadRequest("Invalid venue ID.");

            try
            {
                await _visitService.GetCurrentOccupancyAsync(venueId);

                ViewBag.VenueId = venueId;
                return View(new CheckInDto());
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        // POST: /Visits/CheckIn
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(
            int venueId,
            CheckInDto dto)
        {
            if (venueId <= 0)
                return BadRequest("Invalid venue ID.");

            if (!ModelState.IsValid)
            {
                ViewBag.VenueId = venueId;
                return View(dto);
            }

            try
            {
                var visit = await _visitService.CheckInAsync(dto);

                TempData["SuccessMessage"] =
                    "Check-in completed successfully.";

                return RedirectToAction(
                    nameof(Index),
                    new { venueId = visit.VenueId });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                ViewBag.VenueId = venueId;

                return View(dto);
            }
        }

        // POST: /Visits/CheckOut
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckOut(
            int visitId,
            int venueId)
        {
            if (visitId <= 0 || venueId <= 0)
                return BadRequest();

            try
            {
                var visit = await _visitService.CheckOutAsync(
                    new CheckOutDto
                    {
                        VisitId = visitId
                    });

                TempData["SuccessMessage"] =
                    "Check-out completed successfully.";

                return RedirectToAction(
                    nameof(Index),
                    new { venueId = visit.VenueId });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                TempData["ErrorMessage"] = ex.Message;

                return RedirectToAction(
                    nameof(Index),
                    new { venueId });
            }
        }
    }
}
