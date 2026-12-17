using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Notifications
{
    public class NotificationDeliveryDto
    {
        public int Id { get; set; }
        public int? NotificationId { get; set; }
        public int UserId { get; set; }

        public string Channel { get; set; } = string.Empty;
        public string ToAddress { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string TemplateKey { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;
        public int AttemptCount { get; set; }
        public DateTime? NextAttemptAt { get; set; }
        public string? LastError { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? SentAt { get; set; }
    }
}
