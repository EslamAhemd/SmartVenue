using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Notifications
{
    public class NotificationDelivery : BaseEntity
    {
        // Null for emails that have no in-app notification
        public int? NotificationId { get; set; }
        public Notification? Notification { get; set; }

        public int UserId { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public NotificationChannel Channel { get; set; } = NotificationChannel.Email;

        public string ToAddress { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;

        // Ready-to-send text. The raw QR code is never stored here.
        public string Body { get; set; } = string.Empty;

        public string TemplateKey { get; set; } = string.Empty;

        public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;
        public int AttemptCount { get; set; }
        public DateTime? NextAttemptAt { get; set; }
        public string? LastError { get; set; }
        public DateTime? SentAt { get; set; }
    }
}
