using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Web.ViewModels.Review
{
    public class CreateReviewViewModel
    {
        public int VenueId { get; set; }
        public int VisitId { get; set; }

        [Range(1, 5)]
        public int Rating { get; set; } = 5;

        [StringLength(1000)]
        public string? Comment { get; set; }
    }
}