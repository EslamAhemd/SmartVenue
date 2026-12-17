using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.WaitingList
{
    public class WaitingListEntryDto
    {
        public int Id { get; set; }

        public int VenueId { get; set; }
        public string VenueName { get; set; } = string.Empty;

        public int SessionOccurrenceId { get; set; }
        public DateTime? SessionStartAt { get; set; }

        public int CustomerId { get; set; }
        public int PartySize { get; set; }
        public int Position { get; set; }

        public string Status { get; set; } = string.Empty;

        public int? HeldBookingId { get; set; }
        public DateTime? NotifiedAt { get; set; }
        public DateTime? OfferExpiresAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
