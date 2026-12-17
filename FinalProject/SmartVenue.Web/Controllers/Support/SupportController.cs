using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Support;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces.Support;
using SmartVenue.Web.ViewModels.Support;

namespace SmartVenue.Web.Controllers.CustomerServices
{
    [Authorize]
    public class SupportController : Controller
    {
        private static readonly string[] AllowedImageExtensions =
            { ".jpg", ".jpeg", ".png", ".webp" };

        private const long MaxImageBytes = 5 * 1024 * 1024;

        private readonly ISupportService _supportService;
        private readonly IWebHostEnvironment _env;

        public SupportController(
            ISupportService supportService,
            IWebHostEnvironment env)
        {
            _supportService = supportService;
            _env = env;
        }

        // GET: Support
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var tickets = await _supportService.GetUserSupportTicketsAsync();
            return View(tickets);
        }

        // GET: Support/Create?venueId=1&bookingId=5
        [HttpGet]
        public IActionResult Create(int venueId, int? bookingId)
        {
            return View(new CreateSupportTicketViewModel
            {
                VenueId = venueId,
                RelatedBookingId = bookingId
            });
        }

        // POST: Support/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateSupportTicketViewModel model)
        {
            var imageError = ValidateImage(model.Image);
            if (imageError != null)
                ModelState.AddModelError(nameof(model.Image), imageError);

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var ticket = await _supportService.CreateSupportTicketAsync(
                    new CreateSupportTicketDto
                    {
                        VenueId = model.VenueId,
                        Type = model.Type,
                        RoutedTo = model.RoutedTo,
                        Subject = model.Subject,
                        Body = model.Body,
                        RelatedBookingId = model.RelatedBookingId
                    });

                if (model.Image != null && model.Image.Length > 0)
                {
                    var firstMessageId = ticket.Messages.FirstOrDefault()?.Id;
                    var warning = await TryAttachAsync(
                        ticket.Id, firstMessageId, model.Image);

                    if (warning != null)
                        TempData["Error"] = warning;
                }

                TempData["Success"] = $"Ticket {ticket.TicketCode} was created.";
                return RedirectToAction(nameof(Details), new { id = ticket.Id });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        // GET: Support/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                var ticket = await _supportService.GetSupportTicketByIdAsync(id);

                if (ticket == null)
                    return NotFound();

                return View(ticket);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        // POST: Support/Reply/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reply(int id, string body, IFormFile? image)
        {
            var imageError = ValidateImage(image);
            if (imageError != null)
            {
                TempData["Error"] = imageError;
                return RedirectToAction(nameof(Details), new { id });
            }

            try
            {
                var message = await _supportService.ReplyToSupportTicketAsync(id, body);

                if (image != null && image.Length > 0)
                {
                    var warning = await TryAttachAsync(id, message.Id, image);

                    if (warning != null)
                        TempData["Error"] = warning;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: Support/ChangeStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(
            int id,
            SupportTicketStatus status)
        {
            try
            {
                var ok = await _supportService
                    .ChangeSupportTicketStatusAsync(id, status);

                if (!ok)
                    return NotFound();

                TempData["Success"] = "Ticket status updated.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Support/Inbox  (venue owner, employee or platform admin)
        [HttpGet]
        public async Task<IActionResult> Inbox(int? venueId)
        {
            var tickets = await _supportService.GetSupportInboxAsync(venueId);
            return View(tickets);
        }

        // POST: Support/Assign/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int id, int assigneeUserId)
        {
            try
            {
                var ok = await _supportService.AssignSupportTicketAsync(id, assigneeUserId);

                if (!ok)
                    return NotFound();

                TempData["Success"] = "Ticket assigned.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: Support/Contact?venueId=5  ("Contact us" button)
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> Contact(int? venueId)
        {
            ViewBag.VenueId = venueId;
            return View(await _supportService.GetSupportContactChannelsAsync(venueId));
        }

        // GET: Support/Channels?venueId=5  (venue owner or platform admin)
        [HttpGet]
        public async Task<IActionResult> Channels(int? venueId)
        {
            ViewBag.VenueId = venueId;
            return View(await _supportService.GetSupportContactChannelsAsync(venueId));
        }

        // POST: Support/SaveChannel
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveChannel(SupportContactChannelDto dto)
        {
            try
            {
                await _supportService.SaveSupportContactChannelAsync(dto);
                TempData["Success"] = "Contact channel saved.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Channels), new { venueId = dto.VenueId });
        }


        // ---------------- helpers ----------------

        private static string? ValidateImage(IFormFile? image)
        {
            if (image == null || image.Length == 0)
                return null;

            var ext = Path.GetExtension(image.FileName).ToLowerInvariant();

            if (!AllowedImageExtensions.Contains(ext))
                return "Only JPG, PNG or WEBP images are allowed.";

            if (!image.ContentType.StartsWith(
                    "image/", StringComparison.OrdinalIgnoreCase))
                return "The selected file is not an image.";

            if (image.Length > MaxImageBytes)
                return "The image is too large (max 5 MB).";

            return null;
        }

        // The storage path is decided here, never taken from the form.
        private async Task<string?> TryAttachAsync(
            int ticketId,
            int? messageId,
            IFormFile image)
        {
            string? fullPath = null;

            try
            {
                var ext = Path.GetExtension(image.FileName).ToLowerInvariant();
                var folder = Path.Combine(_env.WebRootPath, "uploads", "support");
                Directory.CreateDirectory(folder);

                var storedName = $"{Guid.NewGuid():N}{ext}";
                fullPath = Path.Combine(folder, storedName);

                await using (var stream = System.IO.File.Create(fullPath))
                {
                    await image.CopyToAsync(stream);
                }

                await _supportService.AddSupportAttachmentAsync(
                    ticketId,
                    messageId,
                    image.FileName,
                    $"/uploads/support/{storedName}",
                    image.ContentType,
                    image.Length);

                return null;
            }
            catch (Exception)
            {
                if (fullPath != null && System.IO.File.Exists(fullPath))
                    System.IO.File.Delete(fullPath);

                return "Your message was saved, but the image could not be attached.";
            }
        }
    }
}