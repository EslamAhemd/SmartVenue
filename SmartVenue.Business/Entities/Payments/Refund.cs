using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.Entities.Payments
{
    public class Refund : BaseEntity
    {
        public string RefundCode { get; set; } = string.Empty;

        public int PaymentTransactionId { get; set; }
        public PaymentTransaction PaymentTransaction { get; set; } = null!;

        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }

        public int? CustomerSubscriptionId { get; set; }
        public CustomerSubscription? CustomerSubscription { get; set; }

        public decimal Amount { get; set; }
        public string Currency { get; set; } = "EGP";
        public RefundStatus Status { get; set; } = RefundStatus.Pending;
        public string? Reason { get; set; }
        public string PolicyApplied { get; set; } = "{}";
        public string? ExternalReference { get; set; }
        public int? RequestedByUserId { get; set; }
        public DateTime? ProcessedAt { get; set; }
        public string? FailureReason { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}