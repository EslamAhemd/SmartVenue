using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Support
{
    public class SupportAttachment : BaseEntity
    {
        public int TicketId { get; set; }
        public SupportTicket Ticket { get; set; } = null!;

        public int? MessageId { get; set; }
        public SupportMessage? Message { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string StoragePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }

        public int UploadedByUserId { get; set; }
    }
}
