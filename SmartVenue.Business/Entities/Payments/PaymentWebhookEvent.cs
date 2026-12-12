using SmartVenue.Business.Common;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.Entities.Payments
{
    public class PaymentWebhookEvent : BaseEntity
    {
        public string Provider { get; set; } = string.Empty;
        public string EventId { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        public string PayloadHash { get; set; } = string.Empty;
        public WebhookEventStatus Status { get; set; } = WebhookEventStatus.Received;

        public int? PaymentTransactionId { get; set; }
        public PaymentTransaction? PaymentTransaction { get; set; }

        public DateTime ReceivedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
    }
}