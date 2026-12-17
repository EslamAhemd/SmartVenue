using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Web.ViewModels.Review
{
    public class ReviewReportViewModel
    {
        public int ReviewId { get; set; }
        public int VenueId { get; set; }

        [Required, StringLength(200)]
        public string Reason { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Details { get; set; }
    }
}