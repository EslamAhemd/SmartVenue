using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Reviews;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Web.ViewModels.Review;

namespace SmartVenue.Web.Controllers.CustomerServices
{
    [Authorize]
    public class ReviewReportController : Controller
    {
        private readonly IReviewService _reviewService;

        public ReviewReportController(IReviewService reviewService)
        {
            _reviewService = reviewService;
        }

        // GET: ReviewReport/Create?reviewId=3&venueId=1
        [HttpGet]
        public IActionResult Create(int reviewId, int venueId)
        {
            return View(new ReviewReportViewModel
            {
                ReviewId = reviewId,
                VenueId = venueId
            });
        }

        // POST: ReviewReport/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ReviewReportViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                await _reviewService.ReportReviewAsync(new ReviewReportDto
                {
                    ReviewId = model.ReviewId,
                    Reason = model.Reason,
                    Details = model.Details
                });

                TempData["Success"] = "Your report was sent. Thank you.";
                return RedirectToAction("VenueReviews", "Review", new { id = model.VenueId });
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