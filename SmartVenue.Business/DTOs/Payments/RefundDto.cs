using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Payments
{
    public sealed class RefundDto
    {
        public int Id { get; set; }
        public string RefundCode { get; set; } = string.Empty;
        public int PaymentTransactionId { get; set; }
        public int? BookingId { get; set; }
        public int? CustomerSubscriptionId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "EGP";
        public RefundStatus Status { get; set; }
        public string? Reason { get; set; }
        public string PolicyApplied { get; set; } = "{}";
        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
        public string? FailureReason { get; set; }
    }
}
