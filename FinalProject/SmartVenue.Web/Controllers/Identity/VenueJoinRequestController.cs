using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces.Identity;
using System.Security.Claims;

namespace SmartVenue.Web.Controllers.Identity
{
    [Authorize]
    public class VenueJoinRequestController : Controller
    {
        private readonly IVenueOnboardingService _onboarding;

        public VenueJoinRequestController(IVenueOnboardingService onboarding) => _onboarding = onboarding;

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // ---------- Requester ----------

        [HttpGet]
        public IActionResult Create() => View(new SubmitVenueJoinRequestDto());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SubmitVenueJoinRequestDto dto)
        {
            if (!ModelState.IsValid) return View(dto);

            var result = await _onboarding.SubmitVenueJoinRequestAsync(CurrentUserId, dto);
            if (!result.Succeeded)
            {
                foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e);
                return View(dto);
            }

            TempData["Success"] = "Your request was submitted. We will review it soon.";
            return RedirectToAction(nameof(Details), new { id = result.Request!.Id });
        }

        [HttpGet]
        public async Task<IActionResult> My()
            => View(await _onboarding.GetVenueJoinRequestsAsync(requesterId: CurrentUserId));

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var request = await _onboarding.GetVenueJoinRequestByIdAsync(id);
            if (request is null) return NotFound();

            // A requester sees only their own request; admins see all.
            if (request.RequesterId != CurrentUserId && !User.IsInRole(AppRoles.PlatformAdmin))
                return Forbid();

            return View(request);
        }

        // ---------- Platform admin ----------

        [HttpGet, Authorize(Roles = AppRoles.PlatformAdmin)]
        public async Task<IActionResult> Index(VenueJoinRequestStatus? status)
        {
            ViewBag.Status = status;
            return View(await _onboarding.GetVenueJoinRequestsAsync(status));
        }

        [HttpPost, Authorize(Roles = AppRoles.PlatformAdmin), ValidateAntiForgeryToken]
        public Task<IActionResult> MarkUnderReview(int id)
            => ReviewAsync(id, VenueJoinRequestStatus.UnderReview, null);

        [HttpPost, Authorize(Roles = AppRoles.PlatformAdmin), ValidateAntiForgeryToken]
        public Task<IActionResult> RequestInfo(int id, string? note)
            => ReviewAsync(id, VenueJoinRequestStatus.NeedsMoreInformation, note);

        [HttpPost, Authorize(Roles = AppRoles.PlatformAdmin), ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string? note)
        {
            var result = await _onboarding.ApproveVenueJoinRequestAsync(id, CurrentUserId, note);
            SetMessage(result, "Request approved. The venue was created and the requester is now a VenueOwner.");
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost, Authorize(Roles = AppRoles.PlatformAdmin), ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? note)
        {
            var result = await _onboarding.RejectVenueJoinRequestAsync(id, CurrentUserId, note ?? string.Empty);
            SetMessage(result, "Request rejected.");
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task<IActionResult> ReviewAsync(int id, VenueJoinRequestStatus status, string? note)
        {
            var result = await _onboarding.ReviewVenueJoinRequestAsync(
                id, CurrentUserId, new ReviewVenueJoinRequestDto { Status = status, Note = note });
            SetMessage(result, "Request updated.");
            return RedirectToAction(nameof(Details), new { id });
        }

        private void SetMessage(VenueJoinRequestResultDto result, string success)
        {
            if (result.Succeeded) TempData["Success"] = success;
            else TempData["Error"] = string.Join(" ", result.Errors);
        }
    }
}
