using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.Interfaces.Payments;

namespace SmartVenue.Web.Services.Payments
{
    public sealed class PaymobGateway : IPaymentGateway
    {
        private static readonly string[] TransactionHmacFields =
        [
            "amount_cents",
            "created_at",
            "currency",
            "error_occured",
            "has_parent_transaction",
            "id",
            "integration_id",
            "is_3d_secure",
            "is_auth",
            "is_capture",
            "is_refunded",
            "is_standalone_payment",
            "is_voided",
            "order.id",
            "owner",
            "pending",
            "source_data.pan",
            "source_data.sub_type",
            "source_data.type",
            "success"
        ];

        private readonly HttpClient _httpClient;
        private readonly PaymobOptions _options;

        public PaymobGateway(HttpClient httpClient, IOptions<PaymobOptions> options)
        {
            _httpClient = httpClient;
            _options = options.Value;
        }

        public async Task<CheckoutSessionDto> CreateCheckoutAsync(
            CreateCheckoutRequestDto request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            EnsureCheckoutConfiguration();

            if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount)
                throw new InvalidOperationException("Paymob requires a positive amount with at most two decimal places.");

            if (!string.Equals(request.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The configured Paymob integration only accepts EGP.");

            if (string.IsNullOrWhiteSpace(request.CustomerPhoneNumber))
                throw new InvalidOperationException("A customer phone number is required for Paymob checkout.");

            var amountCents = decimal.ToInt64(request.Amount * 100m);
            var body = new
            {
                amount = amountCents,
                currency = request.Currency.ToUpperInvariant(),
                payment_methods = _options.PaymentMethodIntegrationIds,
                items = new[]
                {
                    new
                    {
                        name = string.IsNullOrWhiteSpace(request.Description) ? "SmartVenue" : request.Description,
                        amount = amountCents,
                        description = string.IsNullOrWhiteSpace(request.Description) ? "SmartVenue payment" : request.Description,
                        quantity = 1
                    }
                },
                billing_data = new
                {
                    apartment = "NA",
                    first_name = string.IsNullOrWhiteSpace(request.CustomerFirstName) ? "Customer" : request.CustomerFirstName,
                    last_name = string.IsNullOrWhiteSpace(request.CustomerLastName) ? "SmartVenue" : request.CustomerLastName,
                    street = "NA",
                    building = "NA",
                    phone_number = request.CustomerPhoneNumber,
                    city = "Cairo",
                    country = "EG",
                    email = request.CustomerEmail,
                    floor = "NA",
                    state = "Cairo"
                },
                special_reference = request.PaymentCode,
                expiration = _options.ExpirationSeconds,
                notification_url = _options.NotificationUrl,
                redirection_url = _options.RedirectionUrl
            };

            using var message = new HttpRequestMessage(HttpMethod.Post, "v1/intention/")
            {
                Content = JsonContent.Create(body)
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.SecretKey);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"Paymob checkout creation failed with HTTP {(int)response.StatusCode}.");

            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            var clientSecret = root.TryGetProperty("client_secret", out var clientSecretElement)
                ? clientSecretElement.GetString()
                : null;
            var orderId = root.TryGetProperty("intention_order_id", out var orderIdElement)
                ? orderIdElement.ToString()
                : null;

            if (string.IsNullOrWhiteSpace(clientSecret) || string.IsNullOrWhiteSpace(orderId))
                throw new InvalidOperationException("Paymob returned an incomplete checkout response.");

            var checkoutUri = new UriBuilder(_options.CheckoutBaseUrl)
            {
                Query = $"publicKey={Uri.EscapeDataString(_options.PublicKey)}&clientSecret={Uri.EscapeDataString(clientSecret)}"
            };

            return new CheckoutSessionDto
            {
                CheckoutUrl = checkoutUri.Uri.ToString(),
                ExternalReference = orderId
            };
        }

        public async Task<GatewayRefundResultDto> RefundAsync(
            GatewayRefundRequestDto request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            EnsureSecretConfiguration();

            if (string.IsNullOrWhiteSpace(request.ProviderTransactionId))
                throw new ArgumentException("A Paymob transaction ID is required.", nameof(request));
            if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount)
                throw new ArgumentOutOfRangeException(nameof(request), "Refund amount must be positive and have at most two decimal places.");
            if (!string.Equals(request.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The configured Paymob integration only accepts EGP.");

            var amountCents = decimal.ToInt64(request.Amount * 100m);
            var body = new
            {
                transaction_id = request.ProviderTransactionId,
                amount_cents = amountCents.ToString(CultureInfo.InvariantCulture)
            };

            using var message = new HttpRequestMessage(HttpMethod.Post, "api/acceptance/void_refund/refund")
            {
                Content = JsonContent.Create(body)
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.SecretKey);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new GatewayRefundResultDto
                {
                    Succeeded = false,
                    FailureReason = $"Paymob refund failed with HTTP {(int)response.StatusCode}."
                };
            }

            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            var succeeded = root.TryGetProperty("success", out var successElement) && successElement.GetBoolean();
            var pending = root.TryGetProperty("pending", out var pendingElement) && pendingElement.GetBoolean();
            var refundId = root.TryGetProperty("id", out var refundIdElement)
                ? refundIdElement.ToString()
                : null;

            return new GatewayRefundResultDto
            {
                ProviderRefundId = refundId,
                Succeeded = succeeded,
                Pending = pending,
                FailureReason = succeeded || pending ? null : "Paymob did not confirm the refund."
            };
        }

        public Task<bool> VerifyWebhookAsync(
            JsonElement transactionCallback,
            string signature,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(_options.HmacSecret) ||
                string.IsNullOrWhiteSpace(signature) ||
                !transactionCallback.TryGetProperty("obj", out var transactionObject))
            {
                return Task.FromResult(false);
            }

            try
            {
                var concatenatedValues = string.Concat(
                    TransactionHmacFields.Select(field => GetFieldValue(transactionObject, field)));
                var key = Encoding.UTF8.GetBytes(_options.HmacSecret);
                var data = Encoding.UTF8.GetBytes(concatenatedValues);
                var expectedSignature = Convert.ToHexString(HMACSHA512.HashData(key, data)).ToLowerInvariant();
                var expectedBytes = Encoding.ASCII.GetBytes(expectedSignature);
                var suppliedBytes = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());

                var signatureMatches =
                    suppliedBytes.Length == expectedBytes.Length &&
                    CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
                if (!signatureMatches ||
                    !transactionObject.TryGetProperty("created_at", out var createdAtElement) ||
                    !DateTimeOffset.TryParse(
                        createdAtElement.GetString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var createdAt))
                    return Task.FromResult(false);

                var now = DateTimeOffset.UtcNow;
                var isTooOld = createdAt < now.AddSeconds(-Math.Max(1, _options.WebhookMaxAgeSeconds));
                var isFromFuture = createdAt > now.AddSeconds(Math.Max(0, _options.WebhookFutureToleranceSeconds));
                return Task.FromResult(!isTooOld && !isFromFuture);
            }
            catch (InvalidOperationException)
            {
                return Task.FromResult(false);
            }
        }

        private static string GetFieldValue(JsonElement source, string path)
        {
            var current = source;
            foreach (var segment in path.Split('.'))
            {
                if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(segment, out current))
                    throw new InvalidOperationException("The Paymob callback is missing an HMAC field.");
            }

            return current.ValueKind switch
            {
                JsonValueKind.String => current.GetString() ?? string.Empty,
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => current.GetRawText(),
                JsonValueKind.Null => string.Empty,
                _ => throw new InvalidOperationException("The Paymob callback contains an invalid HMAC field.")
            };
        }

        private void EnsureCheckoutConfiguration()
        {
            EnsureSecretConfiguration();
            if (string.IsNullOrWhiteSpace(_options.PublicKey) ||
                _options.PaymentMethodIntegrationIds.Count == 0 ||
                string.IsNullOrWhiteSpace(_options.NotificationUrl) ||
                string.IsNullOrWhiteSpace(_options.RedirectionUrl))
            {
                throw new InvalidOperationException("Paymob checkout settings are incomplete.");
            }
        }

        private void EnsureSecretConfiguration()
        {
            if (string.IsNullOrWhiteSpace(_options.SecretKey))
                throw new InvalidOperationException("Paymob Secret Key is not configured.");

            if (_httpClient.BaseAddress is null)
                _httpClient.BaseAddress = new Uri(_options.BaseUrl, UriKind.Absolute);
        }
    }
}
