namespace SmartVenue.Business.DTOs.Payments
{
    public class GatewayRefundRequestDto
    {
        public string ProviderTransactionId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "EGP";
    }
}