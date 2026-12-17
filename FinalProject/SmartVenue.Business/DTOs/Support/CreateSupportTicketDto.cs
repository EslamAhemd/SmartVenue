using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.Enums;


namespace SmartVenue.Business.DTOs.Support
{
    public class CreateSupportTicketDto
    {
        public int VenueId { get; set; }

        public SupportTicketType Type { get; set; }
        public SupportTarget RoutedTo { get; set; }

        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;

        public int? RelatedBookingId { get; set; }
    }
}
