
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.Booking;

namespace SmartVenue.Web.Controllers.Payment
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    [Route("Payment")]
    public class PaymentController : Controller
    {
        private readonly IPaymentService _paymentService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IBookingService _bookingService;

        public PaymentController(
            IPaymentService paymentService,
             IBookingService bookingService,
            UserManager<ApplicationUser> userManager)
        {
            _paymentService = paymentService;
            _bookingService = bookingService;
            _userManager = userManager;
        }
        [HttpGet("Checkout/{bookingId:int}")]
        public async Task<IActionResult> Checkout(int bookingId)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            var bookings = await _bookingService
                .GetCustomerBookingsAsync(user.Id);

            var booking = bookings.FirstOrDefault(b => b.BookingId == bookingId);

            if (booking == null)
                return NotFound();

            if (!string.Equals(
                booking.Status,
                "Pending",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["PaymentError"] =
                    "This booking does not require payment.";

                return RedirectToAction("Details", "Booking",
                    new { id = bookingId });
            }

            return View(booking);
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreatePaymentDto dto)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            try
            {
                var payment = await _paymentService.CreatePaymentAsync(
                    user.Id,
                    dto);

                TempData["PaymentSuccess"] =
                    $"Payment {payment.PaymentCode} was created successfully.";

                if (payment.Method == SmartVenue.Business.Enums.PaymentMethod.Online &&
                    !string.IsNullOrWhiteSpace(payment.CheckoutUrl))
                    return Redirect(payment.CheckoutUrl);

                return RedirectToAction(nameof(Details), new { id = payment.Id });
            }
            catch (InvalidOperationException ex)
            {
                TempData["PaymentError"] = ex.Message;

                if (dto.BookingId.HasValue)
                    return RedirectToAction("Details", "Booking",
                        new { id = dto.BookingId.Value });

                return RedirectToAction("Index", "Home");
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        [HttpPost("Confirm/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(int id)
        {
            try
            {
                var confirmed = await _paymentService.ConfirmPaymentAsync(id);

                if (!confirmed)
                {
                    TempData["PaymentError"] =
                        "Payment could not be confirmed.";

                    return RedirectToAction(nameof(Details), new { id });
                }

                TempData["PaymentSuccess"] =
                    "Payment confirmed successfully.";

                return RedirectToAction(nameof(Details), new { id });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                TempData["PaymentError"] = ex.Message;
                return RedirectToAction(nameof(Details), new { id });
            }
        }
        // =====================================================
        // PENDING CASH PAYMENTS
        // =====================================================

        [HttpGet("PendingCash")]
        public async Task<IActionResult> PendingCash()
        {
            try
            {
                var payments = await _paymentService
                    .GetPendingCashPaymentsAsync();

                return View(payments);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        // =====================================================
        // CONFIRM CASH PAYMENT
        // =====================================================

        [HttpPost("ConfirmCash/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmCash(int id)
        {
            try
            {
                var confirmed = await _paymentService.ConfirmPaymentAsync(id);

                TempData[confirmed ? "PaymentSuccess" : "PaymentError"] =
                    confirmed
                        ? "Cash payment confirmed successfully."
                        : "Cash payment could not be confirmed.";

                return RedirectToAction(nameof(PendingCash));
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (InvalidOperationException ex)
            {
                TempData["PaymentError"] = ex.Message;
                return RedirectToAction(nameof(PendingCash));
            }
        }


        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var payment = await _paymentService.GetPaymentByIdAsync(id);

                if (payment == null)
                    return NotFound();

                return View(payment);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        [HttpGet("Status/{id:int}")]
        public async Task<IActionResult> Status(int id)
        {
            try
            {
                var status = await _paymentService.GetPaymentStatusAsync(id);

                if (status == null)
                    return NotFound();

                return Json(new { paymentId = id, status });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }
    }
}
