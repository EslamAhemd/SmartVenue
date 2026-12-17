using System;
using System.Collections.Generic;
using System.Text;

using SmartVenue.Business.Common;

namespace SmartVenue.Business.Entities.Venues
{
    public class VenuePolicy : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int CancellationCutoffMinutes { get; set; } = 60;
        public int MaxPartySize { get; set; } = 10;

        // ---- V2 ----
        /// <summary>true: booking is created Pending with HoldExpiresAt and confirmed on payment. false: confirmed immediately (V1 behaviour).</summary>
        public bool RequiresPayment { get; set; }
        public int HoldMinutes { get; set; } = 15;
        public int WaitingListOfferMinutes { get; set; } = 10;
        public bool AllowReviews { get; set; } = true;
        public bool ShowPublicOccupancy { get; set; } = true;

        // ---- V3 ----
        public Enums.RefundPolicyType RefundPolicyType { get; set; } = Enums.RefundPolicyType.None;
        public int? FullRefundCutoffMinutes { get; set; }
        public decimal? PartialRefundPercent { get; set; }
    }
}
