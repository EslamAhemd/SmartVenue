using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Web.ViewModels.Review
{
    public class EditReviewViewModel
    {
        public int ReviewId { get; set; }
        public int VenueId { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(1000)]
        public string? Comment { get; set; }
    }
}