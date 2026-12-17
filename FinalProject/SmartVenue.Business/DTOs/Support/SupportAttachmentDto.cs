using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Support
{
    public class SupportAttachmentDto
    {
        public int Id { get; set; }
        public int TicketId { get; set; }
        public int? MessageId { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string StoragePath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;

        public long SizeBytes { get; set; }

        public int UploadedByUserId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
