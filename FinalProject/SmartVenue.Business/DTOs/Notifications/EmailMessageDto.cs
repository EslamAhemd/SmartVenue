using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Notifications
{
    public class EmailMessageDto
    {
        public string ToAddress { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }
}
