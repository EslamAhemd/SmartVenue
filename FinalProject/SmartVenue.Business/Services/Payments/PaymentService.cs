
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookingEntity = SmartVenue.Business.Entities.BookingEntities.Booking;

using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Payments;
using Microsoft.AspNetCore.Identity;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.WaitingList;
using SmartVenue.Business.Services.Booking;

namespace SmartVenue.Business.Services.Payments
{
    public class PaymentService : IPaymentService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IQrTicketService _qrTicketService;
        private readonly INotificationService _notificationService;
        private readonly IVenueEmployeeService _employees;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly IAuditService _audit;
        private readonly Lazy<IWaitingListService> _waitingList;
        private readonly IPaymentGateway _paymentGateway;
        private readonly ILogger<PaymentService>? _logger;

        public PaymentService(
             IAppDbContext context,
             ICurrentUserService currentUser,
             UserManager<ApplicationUser> userManager,
             IQrTicketService qrTicketService,
             INotificationService notificationService,
             IVenueEmployeeService employees,
             IVenueCatalogService venueCatalog,
             IAuditService audit,
             Lazy<IWaitingListService> waitingList,
             IPaymentGateway paymentGateway,
             ILogger<PaymentService>? logger = null)
        {
            _context = context;
            _currentUser = currentUser;
            _userManager = userManager;
            _qrTicketService = qrTicketService;
            _notificationService = notificationService;
            _employees = employees;
            _venueCatalog = venueCatalog;
            _audit = audit;
            _waitingList = waitingList;
            _paymentGateway = paymentGateway;
            _logger = logger;
        }

        // =====================================================
        // CREATE PAYMENT
        // =====================================================

        public async Task<PaymentDto> CreatePaymentAsync(
            int customerId,
            CreatePaymentDto dto)
        {
            var currentUserId = _currentUser.UserId;

            if (currentUserId == null || currentUserId.Value != customerId)
                throw new UnauthorizedAccessException(
                    "You are not allowed to create payments for this customer.");

            if (dto == null)
                throw new ArgumentNullException(nameof(dto));

            // Payment must belong to exactly one target.
            if (dto.BookingId.HasValue ==
                dto.CustomerSubscriptionId.HasValue)
            {
                throw new InvalidOperationException(
                    "Payment must belong to either a booking or a subscription.");
            }

            if (!Enum.IsDefined(typeof(PaymentMethod), dto.Method))
                throw new InvalidOperationException("Invalid payment method.");

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            var holdExpiredCommitted = false;
            var paymentTransactionCommitted = false;

            try
            {
                int venueId;
                decimal amount;
                var isWalkInPayment = false;

                BookingEntity? booking = null;
                CustomerSubscription? subscription = null;

                // ---------------------------------------------
                // Booking payment
                // ---------------------------------------------

                if (dto.BookingId.HasValue)
                {
                    booking = await _context.Bookings
                        .Include(b => b.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(
                            b => b.Id == dto.BookingId.Value);

                    if (booking == null)
                        throw new InvalidOperationException("Booking not found.");

                    isWalkInPayment = booking.Source == BookingSource.WalkIn;

                    if (isWalkInPayment)
                    {
                        // Walk-in: the payment is recorded by venue staff, in cash.
                        if (dto.Method != PaymentMethod.Cash)
                            throw new InvalidOperationException(
                                "Walk-In bookings can only be paid in cash.");

                        var allowed =
                            await _employees.HasPermissionAsync(
                                customerId, booking.VenueId, "CanRegisterWalkIn") ||
                            await _employees.HasPermissionAsync(
                                customerId, booking.VenueId, "CanConfirmCashPayments");

                        if (!allowed)
                            throw new UnauthorizedAccessException(
                                "You are not allowed to record payments for this venue.");
                    }
                    else
                    {
                        if (booking.CustomerId != customerId)
                            throw new UnauthorizedAccessException(
                                "You do not own this booking.");

                        if (booking.Venue.Policy?.RequiresPayment != true)
                            throw new InvalidOperationException(
                                "This booking does not require payment.");
                    }

                    // Lazy expiry: an unpaid hold that ran out must not be payable.
                    var freed = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context, booking.SessionOccurrenceId, customerId, DateTime.UtcNow);

                    if (freed > 0)
                    {
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        paymentTransactionCommitted = true;
                        holdExpiredCommitted = true;
                        await TriggerWaitingListAsync(booking.SessionOccurrenceId);

                        throw new InvalidOperationException(
                            "The booking payment hold has expired.");
                    }

                    if (booking.Status != BookingStatus.Pending)
                        throw new InvalidOperationException(
                            "Only pending bookings can be paid.");

                    if (!booking.HoldExpiresAt.HasValue ||
                        booking.HoldExpiresAt.Value <= DateTime.UtcNow)
                    {
                        throw new InvalidOperationException(
                            "The booking payment hold has expired.");
                    }

                    venueId = booking.VenueId;
                    amount = booking.TotalAmount;
                }

                // ---------------------------------------------
                // Subscription payment
                // ---------------------------------------------

                else
                {
                    int subscriptionId = dto.CustomerSubscriptionId
                        ?? throw new InvalidOperationException(
                            "Customer subscription ID is required.");

                    subscription = await _context.CustomerSubscriptions
                        .Include(s => s.Plan)
                        .FirstOrDefaultAsync(s => s.Id == subscriptionId);

                    if (subscription == null)
                        throw new InvalidOperationException(
                            "Subscription not found.");

                    if (subscription.CustomerId != customerId)
                        throw new UnauthorizedAccessException(
                            "You do not own this subscription.");

                    if (subscription.Status != SubscriptionStatus.PendingPayment)
                        throw new InvalidOperationException(
                            "Only subscriptions pending payment can be paid.");

                    venueId = subscription.VenueId;
                    amount = subscription.PricePaid;
                }

                if (amount <= 0)
                    throw new InvalidOperationException(
                        "Payment amount must be greater than zero.");

                // Return an existing pending payment instead of
                // creating another one for the same target.

                var existingPayment = await _context.PaymentTransactions
                    .FirstOrDefaultAsync(p =>
                        p.BookingId == dto.BookingId &&
                        p.CustomerSubscriptionId == dto.CustomerSubscriptionId &&
                        (p.Status == PaymentStatus.Pending ||
                         p.Status == PaymentStatus.Paid));

                if (existingPayment != null)
                {
                    await transaction.CommitAsync();
                    paymentTransactionCommitted = true;
                    if (existingPayment.Method == PaymentMethod.Online &&
                        existingPayment.Status == PaymentStatus.Pending)
                    {
                        await EnsureCheckoutSessionAsync(existingPayment, customerId);
                    }
                    return MapToDto(existingPayment);
                }

                var now = DateTime.UtcNow;

                var payment = new PaymentTransaction
                {
                    PaymentCode = $"PAY-{Guid.NewGuid():N}",
                    // Walk-in guests have no account (PaymentTransaction.CustomerId is nullable for them).
                    CustomerId = isWalkInPayment ? null : customerId,
                    VenueId = venueId,

                    BookingId = dto.BookingId,
                    CustomerSubscriptionId = dto.CustomerSubscriptionId,

                    Amount = amount,
                    Currency = "EGP",

                    Method = dto.Method,
                    Status = PaymentStatus.Pending,

                    CreatedAt = now,
                    CreatedBy = customerId
                };

                await _context.PaymentTransactions.AddAsync(payment);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                paymentTransactionCommitted = true;

                if (payment.Method == PaymentMethod.Online)
                    await EnsureCheckoutSessionAsync(payment, customerId);

                return MapToDto(payment);
            }
            catch
            {
                if (!holdExpiredCommitted && !paymentTransactionCommitted)
                    await transaction.RollbackAsync();
                throw;
            }
        }

        private async Task EnsureCheckoutSessionAsync(PaymentTransaction payment, int customerId)
        {
            if (!string.IsNullOrWhiteSpace(payment.CheckoutUrl))
                return;

            var customer = await _userManager.FindByIdAsync(customerId.ToString());
            if (customer == null || string.IsNullOrWhiteSpace(customer.Email) ||
                string.IsNullOrWhiteSpace(customer.PhoneNumber))
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = "A customer email and phone number are required for online payment.";
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                throw new InvalidOperationException(payment.FailureReason);
            }

            try
            {
                var nameParts = customer.FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                var session = await _paymentGateway.CreateCheckoutAsync(new CreateCheckoutRequestDto
                {
                    PaymentId = payment.Id,
                    PaymentCode = payment.PaymentCode,
                    Amount = payment.Amount,
                    Currency = payment.Currency,
                    Description = $"SmartVenue payment {payment.PaymentCode}",
                    CustomerFirstName = nameParts.FirstOrDefault() ?? "Customer",
                    CustomerLastName = nameParts.Length > 1 ? nameParts[1] : "SmartVenue",
                    CustomerEmail = customer.Email,
                    CustomerPhoneNumber = customer.PhoneNumber
                });

                payment.GatewayName = "Paymob";
                payment.ExternalReference = session.ExternalReference;
                payment.CheckoutUrl = session.CheckoutUrl;
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                throw;
            }
        }

        public async Task<RefundDto> RefundPaymentAsync(
            int paymentTransactionId,
            decimal amount,
            string? reason,
            string policyApplied)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("You must be logged in to request a refund.");
            if (amount <= 0 || decimal.Round(amount, 2) != amount)
                throw new InvalidOperationException("Refund amount must be positive and have at most two decimal places.");

            Refund refund;
            var ownsTransaction = _context.Database.CurrentTransaction == null;
            Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction = null;
            if (ownsTransaction)
                transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            try
            {
                var payment = await _context.PaymentTransactions
                    .Include(p => p.Refunds)
                    .FirstOrDefaultAsync(p => p.Id == paymentTransactionId);
                if (payment == null)
                    throw new InvalidOperationException("Payment not found.");

                var user = await _userManager.FindByIdAsync(userId.ToString());
                var isAdmin = user != null && await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin);
                var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(payment.VenueId);
                if (!isAdmin && payment.CustomerId != userId && ownerId != userId)
                    throw new UnauthorizedAccessException("You are not allowed to refund this payment.");
                if (payment.Method != PaymentMethod.Online ||
                    (payment.Status != PaymentStatus.Paid && payment.Status != PaymentStatus.PartiallyRefunded))
                    throw new InvalidOperationException("Only paid online payments can be refunded through the gateway.");

                var reservedRefunds = payment.Refunds
                    .Where(r => r.Status != RefundStatus.Failed && r.Status != RefundStatus.Cancelled)
                    .Sum(r => r.Amount);
                if (reservedRefunds + amount > payment.Amount)
                    throw new InvalidOperationException("The total refunds cannot exceed the original payment amount.");

                refund = new Refund
                {
                    RefundCode = $"REF-{Guid.NewGuid():N}",
                    PaymentTransactionId = payment.Id,
                    BookingId = payment.BookingId,
                    CustomerSubscriptionId = payment.CustomerSubscriptionId,
                    Amount = amount,
                    Currency = payment.Currency,
                    Status = RefundStatus.Pending,
                    Reason = reason,
                    PolicyApplied = string.IsNullOrWhiteSpace(policyApplied) ? "{}" : policyApplied,
                    RequestedByUserId = userId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = userId
                };
                await _context.Refunds.AddAsync(refund);
                payment.UpdatedAt = DateTime.UtcNow; // Touch RowVersion while holding the payment row lock.
                await _context.SaveChangesAsync();
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.RefundRequested,
                    EntityType = nameof(Refund),
                    EntityId = refund.Id.ToString(),
                    VenueId = payment.VenueId,
                    NewValues = new { refund.RefundCode, refund.PaymentTransactionId, refund.Amount, refund.PolicyApplied },
                    ActorUserId = userId
                });
                if (ownsTransaction)
                    await transaction!.CommitAsync();
            }
            catch
            {
                if (ownsTransaction && transaction != null)
                    await transaction.RollbackAsync();
                throw;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
            }

            // The caller may be cancelling a booking/subscription inside its own
            // transaction. In that case the gateway is called after that transaction commits.
            if (ownsTransaction)
                await ProcessRefundAsync(refund.Id);
            return MapToDto(await _context.Refunds.FirstAsync(r => r.Id == refund.Id));
        }

        public async Task<List<RefundDto>> GetRefundsAsync(int? paymentTransactionId = null)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("You must be logged in to view refunds.");
            var user = await _userManager.FindByIdAsync(userId.ToString());
            var isAdmin = user != null && await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin);
            var query = _context.Refunds
                .AsNoTracking()
                .Include(r => r.PaymentTransaction)
                .AsQueryable();
            if (paymentTransactionId.HasValue)
                query = query.Where(r => r.PaymentTransactionId == paymentTransactionId.Value);
            if (!isAdmin)
            {
                var ownedVenueIds = await _venueCatalog.GetOwnedVenueIdsAsync(userId);
                query = query.Where(r => r.PaymentTransaction.CustomerId == userId ||
                                         ownedVenueIds.Contains(r.PaymentTransaction.VenueId));
            }
            return (await query.OrderByDescending(r => r.CreatedAt).ToListAsync())
                .Select(MapToDto).ToList();
        }

        public async Task<bool> RetryRefundAsync(int refundId)
        {
            var userId = _currentUser.UserId;
            var refund = await _context.Refunds.FirstOrDefaultAsync(r => r.Id == refundId);
            if (refund == null)
                return false;
            if (refund.Status != RefundStatus.Failed && refund.Status != RefundStatus.Pending)
                return false;
            var firstAttempt = refund.Status == RefundStatus.Pending &&
                               string.IsNullOrWhiteSpace(refund.ExternalReference) &&
                               string.IsNullOrWhiteSpace(refund.FailureReason);
            if (userId.HasValue)
            {
                var user = await _userManager.FindByIdAsync(userId.Value.ToString());
                var isAdmin = user != null && await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin);
                if (!isAdmin && !(firstAttempt && refund.RequestedByUserId == userId.Value))
                    throw new UnauthorizedAccessException("Only a platform administrator can retry a failed refund.");
            }
            // A known Paymob refund reference means the provider is still processing it;
            // wait for its signed callback instead of creating a second refund.
            if (!string.IsNullOrWhiteSpace(refund.ExternalReference) &&
                string.IsNullOrWhiteSpace(refund.FailureReason))
                return false;
            if (!firstAttempt && refund.UpdatedAt.HasValue && refund.UpdatedAt.Value > DateTime.UtcNow.AddMinutes(-1))
                return false;

            refund.Status = RefundStatus.Pending;
            refund.FailureReason = null;
            refund.ProcessedAt = null;
            refund.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            if (userId.HasValue)
            {
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.RefundRetried,
                    EntityType = nameof(Refund),
                    EntityId = refund.Id.ToString(),
                    VenueId = await _context.PaymentTransactions
                        .Where(p => p.Id == refund.PaymentTransactionId)
                        .Select(p => (int?)p.VenueId)
                        .FirstOrDefaultAsync(),
                    NewValues = new { refund.RefundCode, refund.Amount },
                    ActorUserId = userId.Value
                });
            }
            await ProcessRefundAsync(refund.Id);
            return true;
        }

        private async Task ProcessRefundAsync(int refundId)
        {
            var refund = await _context.Refunds
                .Include(r => r.PaymentTransaction)
                .FirstAsync(r => r.Id == refundId);
            var providerTransactionId = await _context.PaymentWebhookEvents
                .AsNoTracking()
                .Where(e => e.PaymentTransactionId == refund.PaymentTransactionId &&
                            e.Provider == "Paymob" && e.EventType == "transaction.success" &&
                            e.Status == WebhookEventStatus.Processed)
                .OrderByDescending(e => e.ReceivedAt)
                .Select(e => e.EventId)
                .FirstOrDefaultAsync();
            providerTransactionId = providerTransactionId?.Split(':')[0];
            if (string.IsNullOrWhiteSpace(providerTransactionId))
            {
                refund.Status = RefundStatus.Failed;
                refund.FailureReason = "The successful Paymob transaction reference was not found.";
                refund.ProcessedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return;
            }

            refund.Status = RefundStatus.Processing;
            await _context.SaveChangesAsync();
            GatewayRefundResultDto result;
            try
            {
                result = await _paymentGateway.RefundAsync(new GatewayRefundRequestDto
                {
                    ProviderTransactionId = providerTransactionId,
                    Amount = refund.Amount,
                    Currency = refund.Currency
                });
            }
            catch (Exception ex)
            {
                result = new GatewayRefundResultDto { Succeeded = false, FailureReason = ex.Message };
            }

            refund.ExternalReference = result.ProviderRefundId;
            refund.Status = result.Succeeded
                ? RefundStatus.Succeeded
                : RefundStatus.Pending;
            refund.FailureReason = result.Succeeded || result.Pending ? null : result.FailureReason;
            refund.ProcessedAt = result.Succeeded || !result.Pending ? DateTime.UtcNow : null;
            refund.UpdatedAt = DateTime.UtcNow;
            var payment = refund.PaymentTransaction;
            var succeededTotal = await _context.Refunds
                .Where(r => r.PaymentTransactionId == payment.Id && r.Status == RefundStatus.Succeeded)
                .SumAsync(r => (decimal?)r.Amount) ?? 0m;
            if (result.Succeeded)
                succeededTotal += refund.Amount;
            if (succeededTotal >= payment.Amount)
                payment.Status = PaymentStatus.Refunded;
            else if (succeededTotal > 0)
                payment.Status = PaymentStatus.PartiallyRefunded;
            payment.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.RefundProcessed,
                EntityType = nameof(Refund),
                EntityId = refund.Id.ToString(),
                VenueId = payment.VenueId,
                NewValues = new { refund.RefundCode, refund.Status, refund.ExternalReference, refund.FailureReason }
            });
            if (payment.CustomerId.HasValue)
            {
                try
                {
                    await _notificationService.SendNotificationAsync(new SendNotificationDto
                    {
                        UserId = payment.CustomerId.Value,
                        Type = result.Succeeded ? NotificationType.RefundProcessed : NotificationType.RefundFailed,
                        Title = result.Succeeded ? "Refund processed" : "Refund needs attention",
                        Message = result.Succeeded
                            ? $"Refund {refund.RefundCode} for {refund.Amount:N2} {refund.Currency} was processed."
                            : $"Refund {refund.RefundCode} could not be processed yet. It will be retried.",
                        RelatedEntityType = nameof(Refund),
                        RelatedEntityId = refund.Id
                    });
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Refund notification failed for refund {RefundId}.", refund.Id);
                }
            }
        }

        private static RefundDto MapToDto(Refund refund) => new()
        {
            Id = refund.Id,
            RefundCode = refund.RefundCode,
            PaymentTransactionId = refund.PaymentTransactionId,
            BookingId = refund.BookingId,
            CustomerSubscriptionId = refund.CustomerSubscriptionId,
            Amount = refund.Amount,
            Currency = refund.Currency,
            Status = refund.Status,
            Reason = refund.Reason,
            PolicyApplied = refund.PolicyApplied,
            CreatedAt = refund.CreatedAt,
            ProcessedAt = refund.ProcessedAt,
            FailureReason = refund.FailureReason
        };

        private async Task QueueLateRefundAsync(PaymentTransaction payment, DateTime now)
        {
            // Runs inside the payment transaction, together with the seat release.
            payment.Status = PaymentStatus.Paid;
            payment.PaidAt = now;
            payment.UpdatedAt = now;
            await _context.Refunds.AddAsync(new Refund
            {
                RefundCode = $"REF-{Guid.NewGuid():N}",
                PaymentTransactionId = payment.Id,
                BookingId = payment.BookingId,
                Amount = payment.Amount,
                Currency = payment.Currency,
                Status = RefundStatus.Pending,
                Reason = "Payment arrived after the booking hold expired.",
                PolicyApplied = "{\"type\":\"LatePayment\",\"refundPercent\":100}",
                CreatedAt = now
            });
            await _context.SaveChangesAsync();
        }

        public async Task<int> RetryPendingRefundsAsync()
        {
            var now = DateTime.UtcNow;
            var ids = await _context.Refunds.AsNoTracking()
                .Where(r => (r.Status == RefundStatus.Pending || r.Status == RefundStatus.Failed) &&
                            r.ExternalReference == null &&
                            r.CreatedAt > now.AddDays(-3) &&
                            (r.UpdatedAt == null || r.UpdatedAt < now.AddMinutes(-10)))
                .Select(r => r.Id)
                .Take(20)
                .ToListAsync();

            var sent = 0;
            foreach (var id in ids)
                if (await RetryRefundAsync(id))
                    sent++;
            return sent;
        }

        public async Task<bool> HandleGatewayWebhookAsync(JsonElement payload, string signature)
        {
            if (!await _paymentGateway.VerifyWebhookAsync(payload, signature))
                return false;

            if (!payload.TryGetProperty("obj", out var obj) ||
                !obj.TryGetProperty("order", out var order) ||
                !order.TryGetProperty("id", out var orderIdElement) ||
                !obj.TryGetProperty("id", out var transactionIdElement) ||
                !obj.TryGetProperty("amount_cents", out var amountElement) ||
                !obj.TryGetProperty("currency", out var currencyElement) ||
                !obj.TryGetProperty("success", out var successElement))
                return false;

            var externalReference = orderIdElement.ToString();
            var providerTransactionId = transactionIdElement.ToString();
            var amountText = amountElement.ToString();
            var currency = currencyElement.GetString();
            var success = successElement.ValueKind == JsonValueKind.True;
            var pending = obj.TryGetProperty("pending", out var pendingElement) &&
                          pendingElement.ValueKind == JsonValueKind.True;
            var isRefundCallback =
                (obj.TryGetProperty("is_refund", out var isRefundElement) && isRefundElement.ValueKind == JsonValueKind.True) ||
                (obj.TryGetProperty("has_parent_transaction", out var hasParentElement) && hasParentElement.ValueKind == JsonValueKind.True);
            var eventId = $"{providerTransactionId}:{success}:{pending}:{isRefundCallback}";

            if (!long.TryParse(amountText, out var amountCents) || amountCents <= 0 ||
                string.IsNullOrWhiteSpace(externalReference) ||
                string.IsNullOrWhiteSpace(providerTransactionId))
                return false;

            // Only finished events are duplicates. One that failed half-way must be processed
            // again when Paymob retries, otherwise a paid booking is never confirmed.
            var existingEvent = await _context.PaymentWebhookEvents
                .FirstOrDefaultAsync(e => e.Provider == "Paymob" && e.EventId == eventId);
            if (existingEvent != null &&
                (existingEvent.Status == WebhookEventStatus.Processed ||
                 existingEvent.Status == WebhookEventStatus.Ignored))
                return true;

            var payment = await _context.PaymentTransactions
                .FirstOrDefaultAsync(p => p.ExternalReference == externalReference &&
                                          p.Method == PaymentMethod.Online);
            if (isRefundCallback)
            {
                return await HandlePaymobRefundWebhookAsync(
                    payload, obj, payment, providerTransactionId, amountCents, currency, success, pending, eventId);
            }

            var rawPayload = Encoding.UTF8.GetBytes(payload.GetRawText());
            var webhookEvent = existingEvent ?? new PaymentWebhookEvent
            {
                Provider = "Paymob",
                EventId = eventId,
                EventType = success ? "transaction.success" : "transaction.failed",
                PayloadHash = Convert.ToHexString(SHA256.HashData(rawPayload)).ToLowerInvariant(),
                Status = payment == null ? WebhookEventStatus.Ignored : WebhookEventStatus.Received,
                PaymentTransactionId = payment?.Id,
                ReceivedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            };
            if (existingEvent == null)
            {
                await _context.PaymentWebhookEvents.AddAsync(webhookEvent);
                await _context.SaveChangesAsync();
            }

            if (payment == null)
                return true;

            if (payment.Amount * 100m != amountCents ||
                !string.Equals(payment.Currency, currency, StringComparison.OrdinalIgnoreCase))
            {
                webhookEvent.Status = WebhookEventStatus.Failed;
                await _context.SaveChangesAsync();
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.PaymentWebhookRejected,
                    EntityType = nameof(PaymentWebhookEvent),
                    EntityId = webhookEvent.Id.ToString(),
                    VenueId = payment.VenueId,
                    NewValues = new { webhookEvent.Provider, webhookEvent.EventType, Reason = "Amount or currency mismatch." }
                });
                return false;
            }

            if (pending)
            {
                webhookEvent.Status = WebhookEventStatus.Ignored;
                webhookEvent.ProcessedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return true;
            }

            if (success)
            {
                var confirmed = await ConfirmPaymentCoreAsync(payment.Id, null, true);
                if (!confirmed)
                {
                    webhookEvent.Status = WebhookEventStatus.Failed;
                    await _context.SaveChangesAsync();
                    return false;
                }
            }
            else if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
                payment.FailureReason = "Paymob reported that the payment failed.";
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                if (payment.CustomerId.HasValue)
                {
                    try
                    {
                        await _notificationService.SendNotificationAsync(new SendNotificationDto
                        {
                            UserId = payment.CustomerId.Value,
                            Type = NotificationType.PaymentFailed,
                            Title = "Payment failed",
                            Message = $"Payment {payment.PaymentCode} was not completed. You can try again while your booking hold is active.",
                            RelatedEntityType = nameof(PaymentTransaction),
                            RelatedEntityId = payment.Id
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "Payment failure notification failed for payment {PaymentId}.", payment.Id);
                    }
                }
            }

            webhookEvent.Status = WebhookEventStatus.Processed;
            webhookEvent.ProcessedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (success)
            {
                var queued = await _context.Refunds.AsNoTracking()
                    .Where(r => r.PaymentTransactionId == payment.Id &&
                                r.Status == RefundStatus.Pending && r.ExternalReference == null)
                    .Select(r => r.Id)
                    .ToListAsync();
                foreach (var refundId in queued)
                {
                    try { await RetryRefundAsync(refundId); }
                    catch (Exception ex) { _logger?.LogWarning(ex, "Refund {RefundId} will be retried.", refundId); }
                }
            }
            return true;
        }

        private async Task<bool> HandlePaymobRefundWebhookAsync(
            JsonElement payload,
            JsonElement callback,
            PaymentTransaction? payment,
            string providerTransactionId,
            long amountCents,
            string? currency,
            bool success,
            bool pending,
            string eventId)
        {
            var refundEvent = new PaymentWebhookEvent
            {
                Provider = "Paymob",
                EventId = eventId,
                EventType = success ? "refund.success" : "refund.failed",
                PayloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.GetRawText()))).ToLowerInvariant(),
                Status = payment == null ? WebhookEventStatus.Ignored : WebhookEventStatus.Received,
                PaymentTransactionId = payment?.Id,
                ReceivedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            };
            if (await _context.PaymentWebhookEvents.AsNoTracking()
                    .AnyAsync(e => e.Provider == "Paymob" && e.EventId == eventId))
                return true;

            await _context.PaymentWebhookEvents.AddAsync(refundEvent);
            await _context.SaveChangesAsync();
            if (payment == null)
                return true;

            if (!callback.TryGetProperty("parent_transaction", out var parentElement) ||
                parentElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                refundEvent.Status = WebhookEventStatus.Failed;
                await _context.SaveChangesAsync();
                return false;
            }

            var parentTransactionId = parentElement.ToString();
            var originalPaymentExists = await _context.PaymentWebhookEvents
                .AsNoTracking()
                .AnyAsync(e => e.PaymentTransactionId == payment.Id &&
                               e.Provider == "Paymob" &&
                               e.EventType == "transaction.success" &&
                               e.Status == WebhookEventStatus.Processed &&
                               e.EventId.StartsWith(parentTransactionId + ":"));
            var refund = await _context.Refunds
                .FirstOrDefaultAsync(r => r.PaymentTransactionId == payment.Id &&
                                          r.ExternalReference == providerTransactionId);
            if (!originalPaymentExists || refund == null ||
                refund.Amount * 100m != amountCents ||
                !string.Equals(refund.Currency, currency, StringComparison.OrdinalIgnoreCase))
            {
                refundEvent.Status = WebhookEventStatus.Failed;
                await _context.SaveChangesAsync();
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.PaymentWebhookRejected,
                    EntityType = nameof(PaymentWebhookEvent),
                    EntityId = refundEvent.Id.ToString(),
                    VenueId = payment.VenueId,
                    NewValues = new { refundEvent.Provider, refundEvent.EventType, Reason = "Refund callback did not match a pending refund." }
                });
                return false;
            }

            if (pending)
            {
                refund.Status = RefundStatus.Pending;
                refund.UpdatedAt = DateTime.UtcNow;
                refundEvent.Status = WebhookEventStatus.Ignored;
            }
            else if (success)
            {
                refund.Status = RefundStatus.Succeeded;
                refund.FailureReason = null;
                refund.ProcessedAt = DateTime.UtcNow;
                refund.UpdatedAt = DateTime.UtcNow;
                refundEvent.Status = WebhookEventStatus.Processed;
            }
            else
            {
                refund.Status = RefundStatus.Pending;
                refund.FailureReason = "Paymob reported that the refund is not complete yet.";
                refund.ProcessedAt = DateTime.UtcNow;
                refund.UpdatedAt = DateTime.UtcNow;
                refundEvent.Status = WebhookEventStatus.Processed;
            }
            refundEvent.ProcessedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            var succeededTotal = await _context.Refunds
                .Where(r => r.PaymentTransactionId == payment.Id && r.Status == RefundStatus.Succeeded)
                .SumAsync(r => (decimal?)r.Amount) ?? 0m;
            payment.Status = succeededTotal >= payment.Amount
                ? PaymentStatus.Refunded
                : succeededTotal > 0 ? PaymentStatus.PartiallyRefunded : PaymentStatus.Paid;
            payment.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.RefundProcessed,
                EntityType = nameof(Refund),
                EntityId = refund.Id.ToString(),
                VenueId = payment.VenueId,
                NewValues = new { refund.RefundCode, refund.Status, refund.ExternalReference, refund.FailureReason }
            });
            return true;
        }

        // =====================================================
        // CONFIRM PAYMENT
        // =====================================================

        public async Task<bool> ConfirmPaymentAsync(int paymentId)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            return await ConfirmPaymentCoreAsync(paymentId, currentUserId.Value, false);
        }

        private async Task<bool> ConfirmPaymentCoreAsync(int paymentId, int? actorUserId, bool gatewayConfirmed)
        {

            int? occurrenceToProcess = null;
            int? notifyCustomerId = null;
            string? notifyMessage = null;
            int? notifyBookingId = null;
            var confirmed = false;

            await using (var transaction =
                await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var payment = await _context.PaymentTransactions

                        .Include(p => p.Booking)
                            .ThenInclude(b => b!.SessionOccurrence)

                        .Include(p => p.Booking)
                            .ThenInclude(b => b!.Venue)
                                .ThenInclude(v => v.Policy)

                       .Include(p => p.CustomerSubscription)
                            .ThenInclude(s => s!.Plan)
                                   .ThenInclude(plan => plan.Venue)
                        .FirstOrDefaultAsync(p => p.Id == paymentId);

                    if (payment == null)
                        throw new InvalidOperationException(
                            "Payment not found.");

                    if (payment.Method == PaymentMethod.Online && !gatewayConfirmed)
                        throw new InvalidOperationException(
                            "Online payments are confirmed only by the verified Paymob callback.");

                    // Simulated payment can only be confirmed
                    // by the customer who created it.

                    if (!gatewayConfirmed && payment.Method == PaymentMethod.Simulated &&
                        payment.CustomerId != actorUserId)
                    {
                        throw new UnauthorizedAccessException(
                            "Only the payment owner can confirm simulated payment.");
                    }

                    // Cash is confirmed by the venue owner, an employee with
                    // CanConfirmCashPayments (or CanRegisterWalkIn for Walk-in) or a PlatformAdmin.
                    // This is checked here in the Service, not only in the Controller.

                    if (!gatewayConfirmed && payment.Method == PaymentMethod.Cash)
                    {
                        await EnsureCashPaymentPermissionAsync(
                            payment,
                            actorUserId!.Value);
                    }

                    // Idempotency: never process a paid transaction twice.

                    if (payment.Status == PaymentStatus.Paid)
                    {
                        await transaction.CommitAsync();
                        return true;
                    }

                    var now = DateTime.UtcNow;

                    // ---------------------------------------------
                    // Confirm booking payment
                    // ---------------------------------------------

                    if (payment.BookingId.HasValue)
                    {
                        var booking = payment.Booking;

                        if (booking == null)
                            throw new InvalidOperationException(
                                "Payment booking was not found.");

                        // Lazy expiry: expired holds (this one included) are expired
                        // exactly once and their seats go back, inside this transaction.
                        var freed = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                            _context,
                            booking.SessionOccurrenceId,
                            actorUserId,
                            now);

                        if (booking.Status != BookingStatus.Pending ||
                            payment.Status != PaymentStatus.Pending)
                        {
                            var isLateGatewayPayment = gatewayConfirmed &&
                                payment.Status is PaymentStatus.Pending or PaymentStatus.Failed;
                            if (isLateGatewayPayment)
                            {
                                await QueueLateRefundAsync(payment, now);
                                confirmed = true;
                            }
                            else if (freed > 0)
                            {
                                await _context.SaveChangesAsync();
                            }

                            await transaction.CommitAsync();
                            if (freed > 0)
                                occurrenceToProcess = booking.SessionOccurrenceId;

                            goto AfterCommit;
                        }

                        if (booking.Source != BookingSource.WalkIn &&
                            booking.Venue.Policy?.RequiresPayment != true)
                        {
                            throw new InvalidOperationException(
                                "This booking does not require payment.");
                        }

                        var previousStatus = booking.Status;

                        booking.Status = BookingStatus.Confirmed;
                        booking.UpdatedAt = now;
                        booking.UpdatedBy = actorUserId;

                        booking.StatusHistory.Add(
                            new BookingStatusHistory
                            {
                                BookingId = booking.Id,
                                FromStatus = previousStatus,
                                ToStatus = BookingStatus.Confirmed,
                                ChangedByUserId = actorUserId,
                                Reason = "Payment confirmed.",
                                ChangedAt = now,
                                CreatedAt = now,
                                CreatedBy = actorUserId
                            });
                    }

                    // ---------------------------------------------
                    // Confirm subscription payment
                    // ---------------------------------------------

                    else if (payment.CustomerSubscriptionId.HasValue)
                    {
                        if (payment.Status != PaymentStatus.Pending)
                        {
                            await transaction.CommitAsync();
                            return false;
                        }

                        var subscription = payment.CustomerSubscription;

                        if (subscription == null)
                            throw new InvalidOperationException(
                                "Payment subscription was not found.");

                        if (subscription.Status != SubscriptionStatus.PendingPayment)
                        {
                            await transaction.CommitAsync();
                            return false;
                        }

                        var plan = subscription.Plan;

                        subscription.StartsAt = now;

                        subscription.ExpiresAt =
                            plan.DurationDays.HasValue
                                ? now.AddDays(plan.DurationDays.Value)
                                : null;

                        if (plan.PlanType == SubscriptionPlanType.Monthly)
                        {
                            subscription.RemainingUses = null;
                        }
                        else if (plan.PlanType == SubscriptionPlanType.VisitPack)
                        {
                            if (!plan.TotalUses.HasValue ||
                                plan.TotalUses.Value <= 0)
                            {
                                throw new InvalidOperationException(
                                    "Invalid visit pack configuration.");
                            }

                            subscription.RemainingUses = plan.TotalUses.Value;
                        }
                        else
                        {
                            throw new InvalidOperationException(
                                "Unsupported subscription plan type.");
                        }

                        subscription.Status = SubscriptionStatus.Active;
                        notifyCustomerId = payment.CustomerId;
                        notifyMessage = $"Your subscription {plan.Name} is active.";
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "Payment has no valid target.");
                    }

                    // ---------------------------------------------
                    // Update payment
                    // ---------------------------------------------

                    payment.Status = PaymentStatus.Paid;
                    payment.PaidAt = now;
                    payment.ConfirmedByUserId = gatewayConfirmed ? null : actorUserId;
                    payment.UpdatedAt = now;
                    payment.UpdatedBy = gatewayConfirmed ? null : actorUserId;

                    await _context.SaveChangesAsync();

                    // Booking payment: QR ticket is generated INSIDE the same transaction.
                    // Walk-in bookings get their ticket from the Walk-in flow (it needs the token for Check-in).
                    if (payment.BookingId.HasValue)
                    {
                        var booking = payment.Booking
                            ?? throw new InvalidOperationException(
                                "Booking not found for this payment.");

                        if (booking.Source != BookingSource.WalkIn)
                        {
                            await _qrTicketService.GenerateQrTicketForPaymentAsync(
                                booking.Id, gatewayConfirmed);

                            notifyCustomerId = payment.CustomerId;
                            notifyBookingId = booking.Id;
                            notifyMessage =
                                $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} is confirmed.";
                        }
                    }

                    // AuditLog: confirming a cash payment is a sensitive operation (V2 list).
                    if (!gatewayConfirmed && payment.Method == PaymentMethod.Cash)
                    {
                        await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                        {
                            Action = AuditActions.CashPaymentConfirmed,
                            EntityType = nameof(PaymentTransaction),
                            EntityId = payment.Id.ToString(),
                            VenueId = payment.VenueId,
                            NewValues = new
                            {
                                payment.PaymentCode,
                                payment.Amount,
                                payment.BookingId,
                                payment.CustomerSubscriptionId
                            },
                            ActorUserId = actorUserId!.Value
                        });
                    }

                    if (gatewayConfirmed)
                    {
                        await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                        {
                            Action = AuditActions.OnlinePaymentConfirmed,
                            EntityType = nameof(PaymentTransaction),
                            EntityId = payment.Id.ToString(),
                            VenueId = payment.VenueId,
                            NewValues = new { payment.PaymentCode, payment.Amount, payment.GatewayName },
                            ActorUserId = null
                        });
                    }

                    await transaction.CommitAsync();
                    confirmed = true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    // RowVersion: another request confirmed or expired the same payment first.
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    return false;
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

        AfterCommit:

            // ---- after commit: side effects only ----
            if (notifyCustomerId.HasValue && notifyMessage != null)
            {
                await _notificationService.SendNotificationAsync(
                    new SendNotificationDto
                    {
                        UserId = notifyCustomerId.Value,
                        Type = NotificationType.PaymentConfirmed,
                        Title = "Booking Confirmed",
                        Message = notifyMessage,
                        RelatedEntityType = "Booking",
                        RelatedEntityId = notifyBookingId
                    });
            }

            if (occurrenceToProcess.HasValue)
                await TriggerWaitingListAsync(occurrenceToProcess.Value);

            return confirmed;
        }

        private async Task EnsureCashPaymentPermissionAsync(
            PaymentTransaction payment,
            int currentUserId)
        {
            var user = await _userManager.FindByIdAsync(
                currentUserId.ToString());

            if (user == null || !user.IsActive)
                throw new UnauthorizedAccessException(
                    "You are not authorized to confirm cash payments.");

            // Platform Admin can confirm any cash payment.
            if (await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin))
                return;

            // Owner (implicit) or an active employee with the dedicated permission.
            // The walk-in clerk who took the cash may also record it.
            var isWalkInBooking = payment.Booking?.Source == BookingSource.WalkIn;

            var allowed = await _employees.HasPermissionAsync(
                currentUserId, payment.VenueId, "CanConfirmCashPayments");

            if (!allowed && isWalkInBooking)
            {
                allowed = await _employees.HasPermissionAsync(
                    currentUserId, payment.VenueId, "CanRegisterWalkIn");
            }

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You do not have permission to confirm cash payments for this venue.");
        }

        private async Task TriggerWaitingListAsync(int sessionOccurrenceId)
        {
            try
            {
                await _waitingList.Value.ProcessAvailableCapacityAsync(sessionOccurrenceId);
            }
            catch (Exception)
            {
                // Best-effort side effect after the payment transaction committed.
            }
        }

        // =====================================================
        // GET PAYMENT BY ID
        // =====================================================

        public async Task<PaymentDto?> GetPaymentByIdAsync(int paymentId)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var payment = await _context.PaymentTransactions
                .FirstOrDefaultAsync(p =>
                    p.Id == paymentId &&
                    p.CustomerId == currentUserId.Value);

            if (payment == null)
                return null;

            return MapToDto(payment);
        }

        // =====================================================
        // GET PAYMENT STATUS
        // =====================================================

        public async Task<string?> GetPaymentStatusAsync(int paymentId)
        {
            var payment = await GetPaymentByIdAsync(paymentId);

            return payment?.Status.ToString();
        }

        // =====================================================
        // GET PENDING CASH PAYMENTS
        // =====================================================

        public async Task<List<PaymentDto>> GetPendingCashPaymentsAsync()
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var user = await _userManager.FindByIdAsync(
                currentUserId.Value.ToString());

            if (user == null || !user.IsActive)
                throw new UnauthorizedAccessException(
                    "You are not authorized to view pending cash payments.");

            var query = _context.PaymentTransactions
                .Where(p =>
                    p.Method == PaymentMethod.Cash &&
                    p.Status == PaymentStatus.Pending);

            // Platform Admin can view all pending cash payments.
            var isPlatformAdmin = await _userManager.IsInRoleAsync(
                user,
                AppRoles.PlatformAdmin);

            if (!isPlatformAdmin)
            {
                var allowedVenueIds = await _employees.GetManagedVenueIdsAsync(
                    currentUserId.Value,
                    "CanConfirmCashPayments");

                query = query.Where(p =>
                    allowedVenueIds.Contains(p.VenueId));
            }

            var payments = await query
                .OrderBy(p => p.CreatedAt)
                .ToListAsync();

            return payments
                .Select(MapToDto)
                .ToList();
        }

        // =====================================================
        // MAP ENTITY TO DTO
        // =====================================================

        public async Task<List<RevenueSeriesDto>> GetRevenueSeriesAsync(
            int venueId,
            DateTime fromUtc,
            DateTime toUtc,
            bool groupByMonth = false)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in to view venue revenue.");

            if (fromUtc >= toUtc)
                throw new ArgumentException(
                    "The end of the revenue period must be later than its start.",
                    nameof(toUtc));

            var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(venueId);

            if (ownerId != currentUserId.Value)
                throw new UnauthorizedAccessException(
                    "You are not authorized to view revenue for this venue.");

            // The requested range is [fromUtc, toUtc); dates are treated as UTC.
            var paidPayments = await _context.PaymentTransactions
                .AsNoTracking()
                .Where(p =>
                    p.VenueId == venueId &&
                    (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded) &&
                    p.PaidAt.HasValue &&
                    p.PaidAt.Value >= fromUtc &&
                    p.PaidAt.Value < toUtc)
                .Select(p => new
                {
                    PaidAt = p.PaidAt!.Value,
                    p.Amount,
                    RefundedAmount = p.Refunds
                        .Where(r => r.Status == RefundStatus.Succeeded)
                        .Sum(r => (decimal?)r.Amount) ?? 0m
                })
                .ToListAsync();

            DateTime PeriodStart(DateTime value)
            {
                var start = groupByMonth
                    ? new DateTime(value.Year, value.Month, 1)
                    : value.Date;
                return DateTime.SpecifyKind(start, DateTimeKind.Utc);
            }

            var totalsByPeriod = paidPayments
                .GroupBy(p => PeriodStart(p.PaidAt))
                .ToDictionary(
                    group => group.Key,
                    group => new
                    {
                        Revenue = group.Sum(p => Math.Max(0m, p.Amount - p.RefundedAmount)),
                        Count = group.Count()
                    });

            var series = new List<RevenueSeriesDto>();
            var periodStart = PeriodStart(fromUtc);

            while (periodStart < toUtc)
            {
                totalsByPeriod.TryGetValue(periodStart, out var totals);
                series.Add(new RevenueSeriesDto
                {
                    PeriodStartUtc = periodStart,
                    TotalRevenue = totals?.Revenue ?? 0m,
                    TotalPaidTransactions = totals?.Count ?? 0
                });

                periodStart = groupByMonth
                    ? periodStart.AddMonths(1)
                    : periodStart.AddDays(1);
            }

            return series;
        }
        public async Task<RevenueDto> GetRevenueAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    "You must be logged in to view venue revenue.");

            var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(venueId);

            if (ownerId != currentUserId.Value)
                throw new UnauthorizedAccessException(
                    "You are not authorized to view revenue for this venue.");

            var paid = _context.PaymentTransactions
                .AsNoTracking()
                .Where(p =>
                    p.VenueId == venueId &&
                    (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded) &&
                    p.PaidAt.HasValue);

            if (from.HasValue)
                paid = paid.Where(p => p.PaidAt >= from.Value);

            if (to.HasValue)
                paid = paid.Where(p => p.PaidAt <= to.Value);

            var payments = await paid
                .Select(p => new
                {
                    p.Method,
                    p.Amount,
                    RefundedAmount = p.Refunds
                        .Where(r => r.Status == RefundStatus.Succeeded)
                        .Sum(r => (decimal?)r.Amount) ?? 0m
                })
                .ToListAsync();
            var rows = payments
                .GroupBy(p => p.Method)
                .Select(g => new
                {
                    Method = g.Key,
                    Total = g.Sum(p => Math.Max(0m, p.Amount - p.RefundedAmount)),
                    Count = g.Count()
                })
                .ToList();

            return new RevenueDto
            {
                VenueId = venueId,
                TotalRevenue = rows.Sum(r => r.Total),
                TotalPaidTransactions = rows.Sum(r => r.Count),
                CashRevenue = rows.Where(r => r.Method == PaymentMethod.Cash).Sum(r => r.Total),
                SimulatedRevenue = rows.Where(r => r.Method == PaymentMethod.Simulated).Sum(r => r.Total)
            };
        }

        private static PaymentDto MapToDto(PaymentTransaction payment)
        {
            return new PaymentDto
            {
                Id = payment.Id,
                PaymentCode = payment.PaymentCode,

                BookingId = payment.BookingId,
                CustomerSubscriptionId = payment.CustomerSubscriptionId,

                Amount = payment.Amount,
                Currency = payment.Currency,

                Method = payment.Method,
                Status = payment.Status,

                CreatedAt = payment.CreatedAt,
                PaidAt = payment.PaidAt,
                CheckoutUrl = payment.CheckoutUrl
            };
        }
    }
}
