using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Support
{
    public class SupportTicketDto
    {
        public int Id { get; set; }
        public string TicketCode { get; set; } = string.Empty;

        public int VenueId { get; set; }
        public int CreatedByUserId { get; set; }
        public int? AssignedToUserId { get; set; }
        public int? RelatedBookingId { get; set; }

        public string Type { get; set; } = string.Empty;
        public string RoutedTo { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }

        public List<SupportMessageDto> Messages { get; set; } = new();
        public List<SupportAttachmentDto> Attachments { get; set; } = new();
    }
}
