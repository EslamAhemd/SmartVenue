using SmartVenue.Business.Common;

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRCoder;

using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.WalkIn;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.ViewModels.WalkIn;

namespace SmartVenue.Web.Controllers
{
    [Authorize(Roles = AppRoles.VenueOwner + "," + AppRoles.VenueEmployee)]
    public class WalkInController : Controller
    {
        private readonly IWalkInService _walkInService;
        private readonly IVenueManagementService _venueManagementService;
        private readonly IVenueEmployeeService _venueEmployeeService;
        private readonly IVenueSessionService _sessionService;
        private readonly ICurrentUserService _currentUser;

        public WalkInController(
            IWalkInService walkInService,
            IVenueManagementService venueManagementService,
            IVenueEmployeeService venueEmployeeService,
            IVenueSessionService sessionService,
            ICurrentUserService currentUser)
        {
            _walkInService = walkInService;
            _venueManagementService = venueManagementService;
            _venueEmployeeService = venueEmployeeService;
            _sessionService = sessionService;
            _currentUser = currentUser;
        }

        // GET: /WalkIn/Create?venueId=1
        [HttpGet]
        public async Task<IActionResult> Create(
            int venueId,
            DateOnly? date,
            int? sessionOccurrenceId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                return Unauthorized();

            // The menu link has no venue: use the employee's own venue.
            if (venueId <= 0)
                venueId = (await _venueEmployeeService.GetEmployeeVenueIdsAsync(userId.Value)).FirstOrDefault();

            var venue = await _venueManagementService
                .GetVenueByIdAsync(venueId);

            if (venue == null)
                return NotFound();

            var isOwner = venue.OwnerId == userId.Value;

            if (!isOwner)
            {
                var hasPermission =
                    await _venueEmployeeService.HasPermissionAsync(
                        userId.Value,
                        venueId,
                        "CanRegisterWalkIn");

                if (!hasPermission)
                    return Forbid();
            }

            var selectedDate = date ??
                DateOnly.FromDateTime(VenueClock.Now);

            var occurrences =
                await _sessionService.GetSessionOccurrencesAsync(
                    venueId,
                    selectedDate);

            var availableOccurrences = occurrences
                .Where(o =>
                    o.Status == SmartVenue.Business.Enums.SessionOccurrenceStatus.Open &&
                    o.EndAt > VenueClock.Now &&
                    o.AvailableCapacity > 0)
                .ToList();

            var vm = new WalkInCreateViewModel
            {
                VenueId = venue.Id,
                VenueName = venue.Name,
                SessionOccurrenceId = sessionOccurrenceId ?? 0,
                Occurrences = availableOccurrences
            };

            // Do not keep an occurrence that is not in the authorized venue/date list.
            if (vm.SessionOccurrenceId > 0 &&
                !availableOccurrences.Any(o => o.Id == vm.SessionOccurrenceId))
            {
                vm.SessionOccurrenceId = 0;
            }

            return View(vm);
        }

        // POST: /WalkIn/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            WalkInCreateViewModel model)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                return Unauthorized();

            var venue = await _venueManagementService
                .GetVenueByIdAsync(model.VenueId);

            if (venue == null)
                return NotFound();

            var isOwner = venue.OwnerId == userId.Value;

            if (!isOwner)
            {
                var hasPermission =
                    await _venueEmployeeService.HasPermissionAsync(
                        userId.Value,
                        model.VenueId,
                        "CanRegisterWalkIn");

                if (!hasPermission)
                    return Forbid();
            }

            if (!ModelState.IsValid)
            {
                await ReloadOccurrencesAsync(model);
                return View(model);
            }

            try
            {
                var occurrence = await _sessionService
                    .GetSessionOccurrenceByIdAsync(
                        model.SessionOccurrenceId);

                if (occurrence == null ||
                    occurrence.VenueId != model.VenueId)
                {
                    return NotFound();
                }

                var dto = new CreateWalkInDto
                {
                    VenueId = model.VenueId,
                    VenueOfferingId = occurrence.VenueOfferingId,
                    SessionOccurrenceId = model.SessionOccurrenceId,
                    WalkInName = model.WalkInName,
                    WalkInPhone = model.WalkInPhone,

                    Items = model.Items
                        .Where(i => i.Quantity > 0)
                        .Select(i =>
                            new SmartVenue.Business.DTOs.Booking.CreateBookingItemDto
                            {
                                SessionTicketTypeId = i.SessionTicketTypeId,
                                Quantity = i.Quantity
                            })
                        .ToList()
                };

                if (dto.Items.Count == 0)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Please select at least one ticket.");

                    await ReloadOccurrencesAsync(model);
                    return View(model);
                }

                var ticket = await _walkInService
                    .RegisterWalkInAsync(dto);

                // Generate QR image using the original token returned by the service.
                using var qrGenerator = new QRCodeGenerator();

                using var qrCodeData = qrGenerator.CreateQrCode(
                    ticket.Token,
                    QRCodeGenerator.ECCLevel.Q);

                var qrCode = new PngByteQRCode(qrCodeData);

                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                ViewBag.QrCodeImage =
                    Convert.ToBase64String(qrCodeBytes);

                TempData["SuccessMessage"] =
                    "Walk-In booking created and QR ticket generated successfully.";

                return View("~/Views/Qr/Ticket.cshtml", ticket);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);

                await ReloadOccurrencesAsync(model);
                return View(model);
            }
        }

        private async Task ReloadOccurrencesAsync(
            WalkInCreateViewModel model)
        {
            var occurrences =
                await _sessionService.GetSessionOccurrencesAsync(
                    model.VenueId,
                    DateOnly.FromDateTime(VenueClock.Now));

            model.Occurrences = occurrences
                .Where(o =>
                    o.Status == SmartVenue.Business.Enums.SessionOccurrenceStatus.Open &&
                    o.EndAt > VenueClock.Now &&
                    o.AvailableCapacity > 0)
                .ToList();
        }
    }
}
