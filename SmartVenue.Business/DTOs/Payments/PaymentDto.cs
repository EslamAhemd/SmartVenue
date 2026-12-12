
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Payments
{
    public class PaymentDto
    {
        public int Id { get; set; }

        public string PaymentCode { get; set; } = string.Empty;

        public int? BookingId { get; set; }

        public int? CustomerSubscriptionId { get; set; }

        public decimal Amount { get; set; }

        public string Currency { get; set; } = "EGP";

        public PaymentMethod Method { get; set; }

        public PaymentStatus Status { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? PaidAt { get; set; }

        public string? CheckoutUrl { get; set; }
    }
}
