using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Web.ViewModels.Venue;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.DTOs.Subscriptions;

namespace SmartVenue.Web.Controllers.Venue
{
    [Authorize(Roles = AppRoles.VenueOwner)]
    public class VenueController : Controller
    {
        private readonly IVenueManagementService _venueManagementService;
        private readonly IVenueCatalogService _catalogService;
        private readonly IVenueSessionService _sessionService;
        private readonly ICurrentUserService _currentUser;
        private readonly ISubscriptionService _subscriptionService;
        private readonly IBookingService _bookingService;
        private readonly IWebHostEnvironment _environment;

        public VenueController(
                 IVenueManagementService venueManagementService,
                 IVenueCatalogService catalogService,
                 IVenueSessionService sessionService,
                 ICurrentUserService currentUser,
                 ISubscriptionService subscriptionService,
                 IBookingService bookingService,
                 IWebHostEnvironment environment)
        {
            _venueManagementService = venueManagementService;
            _catalogService = catalogService;
            _sessionService = sessionService;
            _currentUser = currentUser;
            _subscriptionService = subscriptionService;
            _bookingService = bookingService;
            _environment = environment;
        }

        private async Task<(VenueDetailsDto? Venue, List<VenueDto> OwnerVenues, IActionResult? ErrorResult)> ResolveOwnerVenueAsync(int? venueId)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null)
                return (null, new(), Unauthorized());

            var ownerVenues = await _venueManagementService.GetVenuesByOwnerAsync(ownerId.Value);
            if (ownerVenues.Count == 0)
                return (null, ownerVenues, null);

            var targetId = venueId ?? ownerVenues[0].Id;
            var venue = await _venueManagementService.GetVenueByIdAsync(targetId);
            if (venue == null)
                return (null, ownerVenues, NotFound());

            if (venue.OwnerId != ownerId.Value)
                return (null, ownerVenues, Forbid());

            return (venue, ownerVenues, null);
        }

        // GET: /Venue/ or /Venue/Index
        [HttpGet]
        public async Task<IActionResult> Index(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;

            if (venue == null)
            {
                return View(new OwnerDashboardViewModel
                {
                    ActiveTab = "Dashboard",
                    OwnerVenues = ownerVenues
                });
            }

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);
            var sessions = await _sessionService.GetVenueSessionsAsync(venue.Id);
            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(venue.Id, 7);
            var stats = await _venueManagementService.GetVenueDashboardStatsAsync(venue.Id);

            var vm = new OwnerDashboardViewModel
            {
                ActiveTab = "Dashboard",
                Venue = venue,
                OwnerVenues = ownerVenues,
                Offerings = offerings,
                Sessions = sessions,
                UpcomingSessions = occurrences,
                Capacity = venue.TotalCapacity,
                InsideNow = stats.InsideNow,
                VisitorsToday = stats.VisitorsToday,
                BookingsToday = stats.BookingsToday,
                RevenueToday = stats.RevenueToday
            };

            return View(vm);
        }

        // GET: /Venue/Profile
        [HttpGet]
        public async Task<IActionResult> Profile(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var policy = await _catalogService.GetVenuePolicyAsync(venue.Id);

            var vm = new VenueProfileEditViewModel
            {
                VenueId = venue.Id,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Status = venue.Status,
                Address = venue.Address,
                City = venue.City,
                TotalCapacity = venue.TotalCapacity,
                CancellationCutoffMinutes = policy?.CancellationCutoffMinutes ?? 60,
                MaxPartySize = policy?.MaxPartySize ?? 10,
                RequiresPayment = policy?.RequiresPayment ?? false,
                ShowPublicOccupancy = policy?.ShowPublicOccupancy ?? true,
                AllowReviews = policy?.AllowReviews ?? true,
                RefundPolicyType = policy?.RefundPolicyType ?? Business.Enums.RefundPolicyType.None,
                FullRefundCutoffMinutes = policy?.FullRefundCutoffMinutes,
                PartialRefundPercent = policy?.PartialRefundPercent
            };

            ViewBag.Venue = venue;
            ViewBag.OwnerVenues = ownerVenues;
            return View(vm);
        }

        // POST: /Venue/UpdateProfile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(VenueProfileEditViewModel model)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(model.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                ViewBag.Venue = venue;
                ViewBag.OwnerVenues = ownerVenues;
                return View("Profile", model);
            }

            var updateDto = new UpdateVenueDto
            {
                Name = model.Name,
                Description = model.Description,
                VenueType = model.VenueType,
                Address = model.Address,
                City = model.City,
                TotalCapacity = model.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted
            };

            await _venueManagementService.UpdateVenueAsync(model.VenueId, updateDto);

            var existingPolicy = await _catalogService.GetVenuePolicyAsync(model.VenueId);
            var policyDto = new VenuePolicyDto
            {
                VenueId = model.VenueId,
                CancellationCutoffMinutes = model.CancellationCutoffMinutes,
                MaxPartySize = model.MaxPartySize,
                RequiresPayment = model.RequiresPayment,
                ShowPublicOccupancy = model.ShowPublicOccupancy,
                AllowReviews = model.AllowReviews,
                HoldMinutes = existingPolicy?.HoldMinutes ?? 15,
                WaitingListOfferMinutes = existingPolicy?.WaitingListOfferMinutes ?? 10,
                RefundPolicyType = model.RefundPolicyType,
                FullRefundCutoffMinutes = model.RefundPolicyType == Business.Enums.RefundPolicyType.None
                    ? null
                    : model.FullRefundCutoffMinutes,
                PartialRefundPercent = model.RefundPolicyType == Business.Enums.RefundPolicyType.Tiered
                    ? model.PartialRefundPercent
                    : null
            };

            try
            {
                await _venueManagementService.UpdateVenuePolicyAsync(model.VenueId, policyDto);
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                ViewBag.Venue = venue;
                ViewBag.OwnerVenues = ownerVenues;
                return View("Profile", model);
            }

            TempData["SuccessMessage"] = "Venue profile and policy updated successfully!";
            return RedirectToAction(nameof(Profile), new { venueId = model.VenueId });
        }

        // POST: /Venue/Publish
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Publish(int venueId)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null) return Unauthorized();

            var published = await _venueManagementService.PublishVenueAsync(venueId, ownerId.Value);
            if (!published)
                return Forbid();

            TempData["SuccessMessage"] = "Your venue is now Published and visible to all customers!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // POST: /Venue/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateVenueDto dto)
        {
            var ownerId = _currentUser.UserId;
            if (ownerId is null) return Unauthorized();

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            dto.OwnerId = ownerId.Value;
            var created = await _venueManagementService.CreateVenueAsync(dto);
            TempData["SuccessMessage"] = $"Venue '{created.Name}' created successfully!";
            return RedirectToAction(nameof(Index), new { venueId = created.Id });
        }

        // POST: /Venue/AddImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddImage(int venueId, VenueImageDto dto, IFormFile? imageFile)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            string? finalUrl = dto.Url?.Trim();

            if (imageFile != null && imageFile.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                var ext = Path.GetExtension(imageFile.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(ext))
                {
                    TempData["ErrorMessage"] = "Allowed image formats: .jpg, .jpeg, .png, .webp, .gif";
                    return RedirectToAction(nameof(Profile), new { venueId });
                }

                const long maxBytes = 5 * 1024 * 1024; // 5 MB
                if (imageFile.Length > maxBytes)
                {
                    TempData["ErrorMessage"] = "Image size must not exceed 5 MB.";
                    return RedirectToAction(nameof(Profile), new { venueId });
                }

                var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "venues");
                Directory.CreateDirectory(uploadsFolder);

                var fileName = $"{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadsFolder, fileName);

                await using var stream = new FileStream(filePath, FileMode.Create);
                await imageFile.CopyToAsync(stream);

                finalUrl = $"/uploads/venues/{fileName}";
            }

            if (string.IsNullOrWhiteSpace(finalUrl))
            {
                TempData["ErrorMessage"] = "Please upload an image file or enter a valid image URL.";
                return RedirectToAction(nameof(Profile), new { venueId });
            }

            dto.VenueId = venueId;
            dto.Url = finalUrl;

            await _venueManagementService.AddVenueImageAsync(venueId, dto);
            TempData["SuccessMessage"] = "Image added successfully!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // POST: /Venue/RemoveImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveImage(int imageId, int venueId)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            await _venueManagementService.RemoveVenueImageAsync(imageId);
            TempData["SuccessMessage"] = "Image removed successfully!";
            return RedirectToAction(nameof(Profile), new { venueId });
        }

        // GET: /Venue/Services
        [HttpGet]
        public async Task<IActionResult> Services(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;

            return View(offerings);
        }

        // GET: /Venue/SubscriptionPlans
        [HttpGet]
        public async Task<IActionResult> SubscriptionPlans(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var plans = await _subscriptionService.GetSubscriptionPlansAsync(venue.Id);
            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            ViewBag.Offerings = offerings;

            return View(plans);
        }
        // POST: /Venue/CreateSubscriptionPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSubscriptionPlan(CreateSubscriptionPlanDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Invalid subscription plan details.";
                return RedirectToAction(nameof(SubscriptionPlans), new { venueId = venue.Id });
            }

            try
            {
                dto.VenueId = venue.Id;
                await _subscriptionService.CreateSubscriptionPlanAsync(dto);

                TempData["SuccessMessage"] = "Subscription plan created successfully!";
            }
            catch (InvalidOperationException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }

            return RedirectToAction(nameof(SubscriptionPlans), new { venueId = venue.Id });
        }
        // POST: /Venue/DeactivateSubscriptionPlan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeactivateSubscriptionPlan(int planId, int venueId)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            try
            {
                var deactivated = await _subscriptionService.DeactivatePlanAsync(planId);

                if (!deactivated)
                {
                    TempData["ErrorMessage"] = "Subscription plan was not found.";
                }
                else
                {
                    TempData["SuccessMessage"] = "Subscription plan deactivated successfully.";
                }
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }

            return RedirectToAction(nameof(SubscriptionPlans), new { venueId = venue.Id });
        }

        // GET: /Venue/EditSubscriptionPlan
        [HttpGet]
        public async Task<IActionResult> EditSubscriptionPlan(int planId, int venueId)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            var plans = await _subscriptionService.GetSubscriptionPlansAsync(venue.Id);
            var plan = plans.FirstOrDefault(p => p.Id == planId);

            if (plan == null)
                return NotFound();

            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.Offerings = offerings;

            return View(plan);
        }



        // GET: /Venue/Sessions
        [HttpGet]
        public async Task<IActionResult> Sessions(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var sessions = await _sessionService.GetVenueSessionsAsync(venue.Id);
            var offerings = await _catalogService.GetVenueOfferingsAsync(venue.Id);
            var occurrences = await _sessionService.GetUpcomingOccurrencesAsync(venue.Id, 7);

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            ViewBag.Offerings = offerings;
            ViewBag.Occurrences = occurrences;

            return View(sessions);
        }

        // GET: /Venue/Bookings
        [HttpGet]
        public async Task<IActionResult> Bookings(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            return View(await _bookingService.GetVenueBookingsAsync(venue.Id));
        }

        // GET: /Venue/OperatingHours
        [HttpGet]
        public async Task<IActionResult> OperatingHours(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var existing = await _venueManagementService.GetOperatingHoursAsync(venue.Id);
            var fullWeek = Enum.GetValues<DayOfWeek>()
                .Select(day => existing.FirstOrDefault(h => h.DayOfWeek == day) ?? new VenueOperatingHourDto
                {
                    VenueId = venue.Id,
                    DayOfWeek = day,
                    OpenTime = new TimeOnly(9, 0),
                    CloseTime = new TimeOnly(22, 0),
                    IsClosed = false
                })
                .ToList();

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            return View(fullWeek);
        }

        // POST: /Venue/SaveOperatingHour
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOperatingHour(VenueOperatingHourDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            try
            {
                if (dto.Id > 0)
                    await _venueManagementService.UpdateOperatingHourAsync(dto.Id, dto);
                else
                    await _venueManagementService.AddOperatingHourAsync(venue.Id, dto);

                TempData["SuccessMessage"] = $"Operating hours for {dto.DayOfWeek} saved successfully.";
            }
            catch (ArgumentException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(OperatingHours), new { venueId = venue.Id });
        }

        // POST: /Venue/SaveAllOperatingHours
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAllOperatingHours(int venueId, List<VenueOperatingHourDto> hours)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            try
            {
                foreach (var hour in hours)
                {
                    hour.VenueId = venue.Id;
                    await _venueManagementService.AddOperatingHourAsync(venue.Id, hour);
                }

                TempData["SuccessMessage"] = "Weekly operating hours saved successfully.";
            }
            catch (ArgumentException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction(nameof(OperatingHours), new { venueId = venue.Id });
        }

        // GET: /Venue/ExternalLinks
        [HttpGet]
        public async Task<IActionResult> ExternalLinks(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            return View(venue.ExternalBookingLinks);
        }

        // POST: /Venue/AddExternalLink
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddExternalLink(ExternalBookingLinkDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please provide a valid URL (https://...).";
                return RedirectToAction(nameof(ExternalLinks), new { venueId = venue.Id });
            }

            await _venueManagementService.AddExternalBookingLinkAsync(venue.Id, dto);
            TempData["SuccessMessage"] = $"External booking link '{dto.Label ?? dto.Url}' added!";
            return RedirectToAction(nameof(ExternalLinks), new { venueId = venue.Id });
        }

        // POST: /Venue/UpdateExternalLink
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateExternalLink(ExternalBookingLinkDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please provide a valid booking URL.";
                return RedirectToAction(nameof(ExternalLinks), new { venueId = venue.Id });
            }

            await _venueManagementService.UpdateExternalBookingLinkAsync(dto.Id, dto);
            TempData["SuccessMessage"] = "External booking link updated!";
            return RedirectToAction(nameof(ExternalLinks), new { venueId = venue.Id });
        }

        // POST: /Venue/VerifyExternalLink
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyExternalLink(int linkId, int venueId, bool isVerified)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            await _venueManagementService.VerifyExternalBookingLinkAsync(linkId, isVerified);
            TempData["SuccessMessage"] = isVerified
                ? "External booking link marked as Official Verified!"
                : "External booking link verification removed.";
            return RedirectToAction(nameof(ExternalLinks), new { venueId = venue.Id });
        }

        // GET: /Venue/Partnership
        [HttpGet]
        public async Task<IActionResult> Partnership(int? venueId)
        {
            var (venue, ownerVenues, error) = await ResolveOwnerVenueAsync(venueId);
            if (error != null) return error;
            if (venue == null) return RedirectToAction(nameof(Index));

            var partnership = await _venueManagementService.GetVenuePartnershipAsync(venue.Id)
                ?? new VenuePartnershipDto
                {
                    VenueId = venue.Id,
                    Status = venue.IsContracted
                        ? SmartVenue.Business.Enums.PartnershipStatus.Active
                        : SmartVenue.Business.Enums.PartnershipStatus.Prospect
                };

            ViewBag.Venue = venue;
            ViewBag.VenueId = venue.Id;
            ViewBag.OwnerVenues = ownerVenues;
            return View(partnership);
        }

        // POST: /Venue/SavePartnership
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePartnership(VenuePartnershipDto dto)
        {
            var (venue, _, error) = await ResolveOwnerVenueAsync(dto.VenueId);
            if (error != null) return error;
            if (venue == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please verify your partnership contract details.";
                return RedirectToAction(nameof(Partnership), new { venueId = venue.Id });
            }

            await _venueManagementService.SaveVenuePartnershipAsync(venue.Id, dto);
            TempData["SuccessMessage"] = $"Partnership updated ({dto.Status}). Venue mode synced cleanly.";
            return RedirectToAction(nameof(Partnership), new { venueId = venue.Id });
        }
    }
}
