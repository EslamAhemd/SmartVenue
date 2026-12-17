using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Support
{
    public class SupportMessageDto
    {
        public int Id { get; set; }
        public int TicketId { get; set; }

        public int SenderUserId { get; set; }
        public string SenderName { get; set; } = string.Empty;

        public string Body { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
