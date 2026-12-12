using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenuePolicyDto
    {
        public int VenueId { get; set; }

        [Range(0, 10080, ErrorMessage = "Cancellation cutoff must be between 0 and 10080 minutes (7 days)")]
        public int CancellationCutoffMinutes { get; set; } = 60;

        [Range(1, 100, ErrorMessage = "Max party size must be between 1 and 100")]
        public int MaxPartySize { get; set; } = 10;
        public bool RequiresPayment { get; set; }

        // ---- V2 ----
        [Range(1, 1440, ErrorMessage = "Hold minutes must be between 1 and 1440")]
        public int HoldMinutes { get; set; } = 15;

        [Range(1, 1440, ErrorMessage = "Waiting list offer minutes must be between 1 and 1440")]
        public int WaitingListOfferMinutes { get; set; } = 10;

        public bool AllowReviews { get; set; } = true;
        public bool ShowPublicOccupancy { get; set; } = true;

        // V3 refund policy contract (implemented by Member 1 in VenuePolicy).
        public SmartVenue.Business.Enums.RefundPolicyType RefundPolicyType { get; set; }
        public int? FullRefundCutoffMinutes { get; set; }
        public decimal? PartialRefundPercent { get; set; }
    }
}
