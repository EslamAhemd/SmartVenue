using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace SmartVenue.Business.Entities.Ticketing
{
    public class QrTicket : BaseEntity
    {
        // V2: exactly one source. Booking / WalkIn tickets use BookingId, Subscription tickets use CustomerSubscriptionId.
        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }

        public int? CustomerSubscriptionId { get; set; }
        public CustomerSubscription? CustomerSubscription { get; set; }

        public TicketType TicketType { get; set; } = TicketType.Booking;

        // V2: back-filled from Booking.VenueId by the migration.
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public string TicketCodeHash { get; set; } = string.Empty;

        public TicketStatus Status { get; set; } = TicketStatus.Active;

        public DateTime IssuedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }

        public ICollection<Visit> Visits { get; set; } = new List<Visit>();
    }
}
