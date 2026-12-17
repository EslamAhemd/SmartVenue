using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Support
{
    public class SupportTicket : BaseEntity
    {
        public string TicketCode { get; set; } = string.Empty;

        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int CreatedByUserId { get; set; }
        public ApplicationUser CreatedByUser { get; set; } = null!;

        public SupportTicketType Type { get; set; }
        public string Subject { get; set; } = string.Empty;

        public int? RelatedBookingId { get; set; }
        public Booking? RelatedBooking { get; set; }

        public SupportTarget RoutedTo { get; set; }

        public int? AssignedToUserId { get; set; }

        public SupportTicketStatus Status { get; set; } = SupportTicketStatus.Open;

        public DateTime? ResolvedAt { get; set; }

        public ICollection<SupportMessage> Messages { get; set; } = new List<SupportMessage>();
        public ICollection<SupportAttachment> Attachments { get; set; } = new List<SupportAttachment>();
    }
}
