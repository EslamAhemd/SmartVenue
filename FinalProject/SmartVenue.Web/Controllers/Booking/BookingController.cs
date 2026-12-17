using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QRCoder;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.ViewModels.Booking;

namespace SmartVenue.Web.Controllers.Booking
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    [Route("Booking")]
    public class BookingController : Controller
    {
        private readonly IBookingService _bookingService;
        private readonly IVenueDiscoveryService _venueDiscoveryService;
        private readonly IVenueSessionService _venueSessionService;
        private readonly UserManager<ApplicationUser> _userManager;

        public BookingController(
            IBookingService bookingService,
            IVenueDiscoveryService venueDiscoveryService,
            IVenueSessionService venueSessionService,
            UserManager<ApplicationUser> userManager)
        {
            _bookingService = bookingService;
            _venueDiscoveryService = venueDiscoveryService;
            _venueSessionService = venueSessionService;
            _userManager = userManager;
        }

        [HttpGet("Create")]
        public async Task<IActionResult> Create(int venueId, int sessionOccurrenceId)
        {
            if (venueId <= 0 || sessionOccurrenceId <= 0)
                return BadRequest("Valid venueId and sessionOccurrenceId are required.");

            var venue = await _venueDiscoveryService.GetVenueDetailsAsync(venueId);
            if (venue == null)
                return NotFound("Venue not found or not published.");

            var occurrence = await _venueSessionService.GetSessionOccurrenceByIdAsync(sessionOccurrenceId);
            if (occurrence == null || occurrence.VenueId != venueId)
                return NotFound("Session slot not found.");

            var offering = venue.Offerings.FirstOrDefault(o => o.Id == occurrence.VenueOfferingId);

            var vm = new CreateBookingViewModel
            {
                VenueId = venue.Id,
                VenueName = venue.Name,
                VenueAddress = venue.Address,
                VenueCity = venue.City,
                VenueOfferingId = occurrence.VenueOfferingId,
                OfferingName = offering?.Name ?? "Standard Session",
                SessionOccurrenceId = occurrence.Id,
                SessionName = occurrence.SessionName,
                StartAt = occurrence.StartAt,
                EndAt = occurrence.EndAt,
                AvailableCapacity = occurrence.AvailableCapacity,
                MaxPartySize = venue.Policy?.MaxPartySize ?? 10,
                CancellationCutoffMinutes = venue.Policy?.CancellationCutoffMinutes ?? 60,
                Items = occurrence.TicketTypes.Select((t, idx) => new BookingTicketSelectionItem
                {
                    SessionTicketTypeId = t.Id,
                    Name = t.Name,
                    Price = t.Price,
                    Quantity = idx == 0 ? 1 : 0
                }).ToList()
            };

            return View(vm);
        }

        [HttpPost("Confirm")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(CreateBookingViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            var selectedItems = model.Items
                .Where(i => i.Quantity > 0)
                .Select(i => new CreateBookingItemDto
                {
                    SessionTicketTypeId = i.SessionTicketTypeId,
                    Quantity = i.Quantity
                })
                .ToList();

            if (selectedItems.Count == 0)
            {
                TempData["BookingError"] = "Please select at least 1 ticket.";
                return RedirectToAction(nameof(Create), new
                {
                    venueId = model.VenueId,
                    sessionOccurrenceId = model.SessionOccurrenceId
                });
            }

            try
            {
                var dto = new CreateBookingDto
                {
                    VenueId = model.VenueId,
                    VenueOfferingId = model.VenueOfferingId,
                    SessionOccurrenceId = model.SessionOccurrenceId,
                    Items = selectedItems
                };

                var booking = await _bookingService.CreateBookingAsync(user.Id, dto);

                if (string.Equals(booking.Status, "Pending", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["BookingInfo"] =
                        $"Booking {booking.BookingCode} created. Please complete your payment.";

                    return RedirectToAction("Checkout", "Payment",
                        new { bookingId = booking.BookingId });
                }

                if (!string.IsNullOrWhiteSpace(booking.QrToken))
                {
                    TempData["NewBookingQrToken"] = booking.QrToken;
                }

                TempData["BookingSuccess"] =
                    $"Booking {booking.BookingCode} confirmed! Your QR pass is ready.";

                return RedirectToAction(nameof(Details), new { id = booking.BookingId });
            }
            catch (InvalidOperationException ex)
            {
                TempData["BookingError"] = ex.Message;
                return RedirectToAction(nameof(Create), new
                {
                    venueId = model.VenueId,
                    sessionOccurrenceId = model.SessionOccurrenceId
                });
            }
        }

        [HttpGet("Details/{id}")]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var bookings = await _bookingService
                .GetCustomerBookingsAsync(user.Id);

            var booking = bookings.FirstOrDefault(b => b.BookingId == id);

            if (booking == null)
                return NotFound();

            if (TempData["NewBookingQrToken"] is string qrToken && !string.IsNullOrWhiteSpace(qrToken))
            {
                using var qrGenerator = new QRCodeGenerator();
                using var qrCodeData = qrGenerator.CreateQrCode(qrToken, QRCodeGenerator.ECCLevel.Q);
                var qrCode = new PngByteQRCode(qrCodeData);
                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                ViewBag.QrCodeImage = Convert.ToBase64String(qrCodeBytes);
                ViewBag.QrToken = qrToken;
            }

            return View(booking);
        }

        [HttpGet("MyBookings")]
        public async Task<IActionResult> MyBookings()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var bookings = await _bookingService
                .GetCustomerBookingsAsync(user.Id);

            return View(bookings);
        }

        [HttpGet("AvailableCapacity")]
        public async Task<IActionResult> AvailableCapacity(
            [FromQuery] int sessionOccurrenceId)
        {
            var capacity = await _bookingService
                .GetAvailableCapacityAsync(sessionOccurrenceId);

            return Ok(new
            {
                AvailableCapacity = capacity
            });
        }

        [HttpPost("Create")]
        public async Task<IActionResult> Create(
            [FromBody] CreateBookingDto dto)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            try
            {
                var booking = await _bookingService
                    .CreateBookingAsync(user.Id, dto);

                return Ok(booking);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        [HttpPost("Cancel/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var result = await _bookingService
                .CancelBookingAsync(id, user.Id);

            if (!result)
            {
                TempData["BookingError"] = "Booking cannot be cancelled (it may have passed the venue cancellation cutoff or is already cancelled).";
                return RedirectToAction(nameof(MyBookings));
            }

            TempData["BookingSuccess"] = "Booking cancelled successfully.";

            return RedirectToAction(nameof(MyBookings));
        }
    }
}
