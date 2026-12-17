using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Reviews;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Web.ViewModels.Review;

namespace SmartVenue.Web.Controllers.CustomerServices
{
    [Authorize]
    public class ReviewController : Controller
    {
        private readonly IReviewService _reviewService;
        private readonly ICurrentUserService _currentUser;

        public ReviewController(
            IReviewService reviewService,
            ICurrentUserService currentUser)
        {
            _reviewService = reviewService;
            _currentUser = currentUser;
        }

        // GET: Review/VenueReviews/5  (public)
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> VenueReviews(int id)
        {
            ViewBag.CurrentUserId = _currentUser.UserId;

            return View(new VenueReviewsViewModel
            {
                VenueId = id,
                Summary = await _reviewService.GetVenueRatingSummaryAsync(id),
                Reviews = await _reviewService.GetVenueReviewsAsync(id)
            });
        }

        // GET: Review/Create?venueId=1&visitId=7
        [HttpGet]
        public IActionResult Create(int venueId, int visitId)
        {
            return View(new CreateReviewViewModel
            {
                VenueId = venueId,
                VisitId = visitId,
                Rating = 5
            });
        }

        // POST: Review/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateReviewViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                await _reviewService.CreateReviewAsync(new CreateReviewDto
                {
                    VenueId = model.VenueId,
                    VisitId = model.VisitId,
                    Rating = model.Rating,
                    Comment = model.Comment
                });

                TempData["Success"] = "Thank you! Your review was published.";
                return RedirectToAction(nameof(VenueReviews), new { id = model.VenueId });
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

        // GET: Review/Edit?id=3&venueId=1
        [HttpGet]
        public async Task<IActionResult> Edit(int id, int venueId)
        {
            var reviews = await _reviewService.GetVenueReviewsAsync(venueId);
            var review = reviews.FirstOrDefault(r => r.Id == id);

            if (review == null)
                return NotFound();

            if (review.CustomerId != _currentUser.UserId)
                return Forbid();

            return View(new EditReviewViewModel
            {
                ReviewId = id,
                VenueId = venueId,
                Rating = review.Rating,
                Comment = review.Comment
            });
        }

        // POST: Review/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditReviewViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                await _reviewService.UpdateReviewAsync(new UpdateReviewDto
                {
                    ReviewId = model.ReviewId,
                    Rating = model.Rating,
                    Comment = model.Comment
                });

                TempData["Success"] = "Your review was updated.";
                return RedirectToAction(nameof(VenueReviews), new { id = model.VenueId });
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
    }
}