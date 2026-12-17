using System;
using System.Collections.Generic;
using System.Text;


namespace SmartVenue.Business.DTOs.Ticketing
{
    public class QrTicketDto
    {
        public int Id { get; set; }

        public int? BookingId { get; set; }

        public int? CustomerSubscriptionId { get; set; }

        public string Token { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public DateTime IssuedAt { get; set; }

        public DateTime? ExpiresAt { get; set; }
    }
}
