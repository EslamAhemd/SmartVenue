using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Venues
{
    public class VenueExternalBookingLink : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public string Url { get; set; } = string.Empty;
        public string? Label { get; set; }

        public bool IsVerified { get; set; }
        public int? VerifiedByUserId { get; set; }
        public DateTime? VerifiedAt { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
