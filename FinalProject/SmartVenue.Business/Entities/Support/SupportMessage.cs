using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Support
{
    public class SupportMessage : BaseEntity
    {
        public int TicketId { get; set; }
        public SupportTicket Ticket { get; set; } = null!;

        public int SenderUserId { get; set; }

        public string Body { get; set; } = string.Empty;
    }
}
