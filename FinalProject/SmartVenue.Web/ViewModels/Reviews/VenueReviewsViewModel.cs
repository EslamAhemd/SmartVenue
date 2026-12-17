using SmartVenue.Business.DTOs.Reviews;

namespace SmartVenue.Web.ViewModels.Review
{
    public class VenueReviewsViewModel
    {
        public int VenueId { get; set; }
        public ReviewRatingSummaryDto Summary { get; set; } = new();
        public List<ReviewDto> Reviews { get; set; } = new();
    }
}