
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Payments
{
    public class CreatePaymentDto
    {
        public int? BookingId { get; set; }

        public int? CustomerSubscriptionId { get; set; }

        public PaymentMethod Method { get; set; } = PaymentMethod.Simulated;
    }
}
