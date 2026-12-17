
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.VenueEmployee;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Roles = AppRoles.VenueOwner)]
    public class VenueEmployeeController : Controller
    {
        private readonly IVenueEmployeeService _employeeService;
        private readonly ICurrentUserService _currentUser;

        public VenueEmployeeController(
            IVenueEmployeeService employeeService,
            ICurrentUserService currentUser)
        {
            _employeeService = employeeService;
            _currentUser = currentUser;
        }

        // GET: /VenueEmployee/Index?venueId=1
        [HttpGet]
        public async Task<IActionResult> Index(int venueId)
        {
            if (_currentUser.UserId == null)
                return Unauthorized();

            var employees =
                await _employeeService.GetVenueEmployeesAsync(venueId);

            ViewBag.VenueId = venueId;

            return View(employees);
        }

        // GET: /VenueEmployee/Create?venueId=1
        [HttpGet]
        public async Task<IActionResult> Create(int venueId)
        {
            try
            {
                // This also verifies that the current user owns the venue.
                await _employeeService.GetVenueEmployeesAsync(venueId);

                var model = new CreateVenueEmployeeDto
                {
                    VenueId = venueId,
                    CanScanTickets = true
                };

                return View(model);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception)
            {
                return NotFound();
            }
        }

        // POST: /VenueEmployee/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            CreateVenueEmployeeDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            await _employeeService.AddVenueEmployeeAsync(dto);

            TempData["SuccessMessage"] =
                "Employee added successfully!";

            return RedirectToAction(
                nameof(Index),
                new { venueId = dto.VenueId });
        }

        // GET: /VenueEmployee/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var employee =
                await _employeeService.GetEmployeeByIdAsync(id);

            if (employee == null)
                return NotFound();

            var model = new UpdateVenueEmployeeDto
            {
                IsActive = employee.IsActive,
                CanScanTickets = employee.CanScanTickets,
                CanRegisterWalkIn = employee.CanRegisterWalkIn,
                CanAdjustOccupancy = employee.CanAdjustOccupancy,
                CanConfirmCashPayments = employee.CanConfirmCashPayments
            };

            ViewBag.EmployeeId = employee.Id;
            ViewBag.EmployeeName = employee.EmployeeName;
            ViewBag.VenueId = employee.VenueId;

            return View(model);
        }

        // POST: /VenueEmployee/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            UpdateVenueEmployeeDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            var employee =
                await _employeeService.GetEmployeeByIdAsync(id);

            if (employee == null)
                return NotFound();

            var updated =
                await _employeeService.UpdateVenueEmployeeAsync(id, dto);

            if (updated == null)
                return NotFound();

            TempData["SuccessMessage"] =
                "Employee permissions updated successfully!";

            return RedirectToAction(
                nameof(Index),
                new { venueId = employee.VenueId });
        }

        // POST: /VenueEmployee/Deactivate/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id)
        {
            var employee =
                await _employeeService.GetEmployeeByIdAsync(id);

            if (employee == null)
                return NotFound();

            var deactivated =
                await _employeeService.DeactivateVenueEmployeeAsync(id);

            TempData[deactivated ? "SuccessMessage" : "ErrorMessage"] =
                deactivated
                    ? "Employee deactivated successfully!"
                    : "Employee is already inactive.";

            return RedirectToAction(
                nameof(Index),
                new { venueId = employee.VenueId });
        }
    }
}
