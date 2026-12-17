using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Ticketing
{
    public class GenerateQrTicketDto
    {
        public int? BookingId { get; set; }

        public int? CustomerSubscriptionId { get; set; }
    }
}