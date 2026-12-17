using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.WaitingList
{
    public class WaitingListEntry : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int SessionOccurrenceId { get; set; }
        public SessionOccurrence SessionOccurrence { get; set; } = null!;

        public int CustomerId { get; set; }
        public ApplicationUser Customer { get; set; } = null!;

        public int PartySize { get; set; }

        public WaitingListStatus Status { get; set; } = WaitingListStatus.Waiting;

        /// <summary>The real Hold created when the offer is sent.</summary>
        public int? HeldBookingId { get; set; }
        public Booking? HeldBooking { get; set; }

        public DateTime? NotifiedAt { get; set; }
        public DateTime? OfferExpiresAt { get; set; }

        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}
