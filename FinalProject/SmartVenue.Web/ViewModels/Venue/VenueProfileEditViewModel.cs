using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.Enums;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class VenueProfileEditViewModel
    {
        public int VenueId { get; set; }

        [Required(ErrorMessage = "Venue name is required")]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        public VenueType VenueType { get; set; }

        public VenueStatus Status { get; set; }

        [Required(ErrorMessage = "Address is required")]
        [MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "City is required")]
        [MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [Range(1, 100000, ErrorMessage = "Max capacity must be at least 1")]
        public int TotalCapacity { get; set; }

        [Range(0, 10080)]
        public int CancellationCutoffMinutes { get; set; } = 60;

        [Range(1, 100)]
        public int MaxPartySize { get; set; } = 10;

        public bool ShowPublicOccupancy { get; set; } = true;
        public bool AllowReviews { get; set; } = true;
        public bool RequiresPayment { get; set; }

        // ---- V3 Refund Policy ----
        public RefundPolicyType RefundPolicyType { get; set; } = RefundPolicyType.None;

        [Range(0, 10080, ErrorMessage = "Full refund cutoff minutes must be 0 or greater")]
        public int? FullRefundCutoffMinutes { get; set; }

        [Range(0, 100, ErrorMessage = "Partial refund percentage must be between 0 and 100")]
        public decimal? PartialRefundPercent { get; set; }
    }
}
