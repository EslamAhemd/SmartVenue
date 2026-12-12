namespace SmartVenue.Business.DTOs.Payments
{
    public class CheckoutSessionDto
    {
        public string CheckoutUrl { get; set; } = string.Empty;
        public string ExternalReference { get; set; } = string.Empty;
    }
}