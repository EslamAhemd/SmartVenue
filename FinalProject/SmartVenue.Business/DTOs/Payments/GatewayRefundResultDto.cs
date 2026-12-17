namespace SmartVenue.Business.DTOs.Payments
{
    public class GatewayRefundResultDto
    {
        public string? ProviderRefundId { get; set; }
        public bool Succeeded { get; set; }
        public bool Pending { get; set; }
        public string? FailureReason { get; set; }
    }
}