
using SmartVenue.Business.DTOs.Payments;
using System.Collections.Generic;
using System.Text.Json;

namespace SmartVenue.Business.Interfaces.Payments
{
    public interface IPaymentService
    {
        Task<PaymentDto> CreatePaymentAsync(
            int customerId,
            CreatePaymentDto dto);

        Task<bool> ConfirmPaymentAsync(
            int paymentId);

        Task<bool> HandleGatewayWebhookAsync(JsonElement payload, string signature);

        Task<RefundDto> RefundPaymentAsync(
            int paymentTransactionId,
            decimal amount,
            string? reason,
            string policyApplied);
        Task<List<RefundDto>> GetRefundsAsync(int? paymentTransactionId = null);
        Task<bool> RetryRefundAsync(int refundId);
        Task<int> RetryPendingRefundsAsync();

        Task<PaymentDto?> GetPaymentByIdAsync(
            int paymentId);

        Task<string?> GetPaymentStatusAsync(
            int paymentId);

        Task<List<PaymentDto>> GetPendingCashPaymentsAsync();
        Task<List<RevenueSeriesDto>> GetRevenueSeriesAsync(
            int venueId,
            DateTime fromUtc,
            DateTime toUtc,
            bool groupByMonth = false);
        Task<RevenueDto> GetRevenueAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null);
    }
}
