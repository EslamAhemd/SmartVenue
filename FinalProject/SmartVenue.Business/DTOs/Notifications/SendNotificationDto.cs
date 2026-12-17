using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Notifications
{
    public class SendNotificationDto
    {
        public int UserId { get; set; }
        public NotificationType Type { get; set; } = NotificationType.General;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? RelatedEntityType { get; set; }
        public int? RelatedEntityId { get; set; }
    }
}
