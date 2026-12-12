using SmartVenue.Business.DTOs.Payments;
using System.Text.Json;

namespace SmartVenue.Business.Interfaces.Payments
{
    public interface IPaymentGateway
    {
        Task<CheckoutSessionDto> CreateCheckoutAsync(
            CreateCheckoutRequestDto request,
            CancellationToken cancellationToken = default);

        Task<GatewayRefundResultDto> RefundAsync(
            GatewayRefundRequestDto request,
            CancellationToken cancellationToken = default);

        Task<bool> VerifyWebhookAsync(
            JsonElement transactionCallback,
            string signature,
            CancellationToken cancellationToken = default);
    }
}