namespace SmartVenue.Web.Services.Payments
{
    public sealed class PaymobOptions
    {
        public string BaseUrl { get; set; } = "https://accept.paymob.com/";
        public string CheckoutBaseUrl { get; set; } = "https://accept.paymob.com/unifiedcheckout/";
        public string SecretKey { get; set; } = string.Empty;
        public string PublicKey { get; set; } = string.Empty;
        public string HmacSecret { get; set; } = string.Empty;
        public List<int> PaymentMethodIntegrationIds { get; set; } = new();
        public string NotificationUrl { get; set; } = string.Empty;
        public string RedirectionUrl { get; set; } = string.Empty;
        public int ExpirationSeconds { get; set; } = 900;
        public int WebhookMaxAgeSeconds { get; set; } = 86400;
        public int WebhookFutureToleranceSeconds { get; set; } = 300;
    }
}
