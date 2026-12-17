
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.DTOs.Subscriptions;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Subscriptions
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly Lazy<IPaymentService> _paymentService;
        private readonly IQrTicketService _qrTicketService;
        private readonly ILogger<SubscriptionService>? _logger;

        public SubscriptionService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IVenueCatalogService venueCatalog,
            Lazy<IPaymentService> paymentService,
            IQrTicketService qrTicketService,
            ILogger<SubscriptionService>? logger = null)
        {
            _context = context;
            _currentUser = currentUser;
            _venueCatalog = venueCatalog;
            _paymentService = paymentService;
            _qrTicketService = qrTicketService;
            _logger = logger;
        }

        // ==========================================
        // SUBSCRIPTION PLAN MANAGEMENT
        // ==========================================

        public async Task<SubscriptionPlanDto> CreateSubscriptionPlanAsync(
            CreateSubscriptionPlanDto dto)
        {
            var userId = GetCurrentUserId();

            ValidatePlanData(
                dto.Name,
                dto.PlanType,
                dto.DurationDays,
                dto.TotalUses,
                dto.Price);

            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == dto.VenueId);

            if (venue == null)
                throw new InvalidOperationException("Venue not found.");

            EnsureVenueOwner(venue.OwnerId, userId);

            await ValidateVenueOfferingAsync(
                dto.VenueOfferingId,
                dto.VenueId);

            var plan = new SubscriptionPlan
            {
                VenueId = dto.VenueId,
                VenueOfferingId = dto.VenueOfferingId,
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                PlanType = (SubscriptionPlanType)dto.PlanType,
                DurationDays = dto.DurationDays,
                TotalUses = dto.PlanType == (int)SubscriptionPlanType.VisitPack
                    ? dto.TotalUses
                    : null,
                Price = dto.Price,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _context.SubscriptionPlans.AddAsync(plan);
            await _context.SaveChangesAsync();

            return MapPlanToDto(plan);
        }

        public async Task<SubscriptionPlanDto?> UpdateSubscriptionPlanAsync(
            int planId,
            UpdateSubscriptionPlanDto dto)
        {
            var userId = GetCurrentUserId();

            var plan = await _context.SubscriptionPlans
                .Include(p => p.Venue)
                .FirstOrDefaultAsync(p => p.Id == planId);

            if (plan == null)
                return null;

            EnsureVenueOwner(plan.Venue.OwnerId, userId);

            ValidatePlanData(
                dto.Name,
                dto.PlanType,
                dto.DurationDays,
                dto.TotalUses,
                dto.Price);

            await ValidateVenueOfferingAsync(
                dto.VenueOfferingId,
                plan.VenueId);

            plan.VenueOfferingId = dto.VenueOfferingId;
            plan.Name = dto.Name.Trim();
            plan.Description = dto.Description?.Trim();
            plan.PlanType = (SubscriptionPlanType)dto.PlanType;
            plan.DurationDays = dto.DurationDays;
            plan.TotalUses = dto.PlanType == (int)SubscriptionPlanType.VisitPack
                ? dto.TotalUses
                : null;
            plan.Price = dto.Price;
            plan.IsActive = dto.IsActive;
            plan.UpdatedAt = DateTime.UtcNow;
            plan.UpdatedBy = userId;

            await _context.SaveChangesAsync();

            return MapPlanToDto(plan);
        }

        public async Task<bool> DeactivatePlanAsync(int planId)
        {
            var userId = GetCurrentUserId();

            var plan = await _context.SubscriptionPlans
                .Include(p => p.Venue)
                .FirstOrDefaultAsync(p => p.Id == planId);

            if (plan == null)
                return false;

            EnsureVenueOwner(plan.Venue.OwnerId, userId);

            if (!plan.IsActive)
                return true;

            plan.IsActive = false;
            plan.UpdatedAt = DateTime.UtcNow;
            plan.UpdatedBy = userId;

            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<List<SubscriptionPlanDto>> GetSubscriptionPlansAsync(
            int venueId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return new List<SubscriptionPlanDto>();

            var userId = _currentUser.UserId;
            var isOwner = userId.HasValue &&
                          venue.OwnerId == userId.Value;

            var query = _context.SubscriptionPlans
                .Where(p => p.VenueId == venueId);

            if (!isOwner)
            {
                if (venue.Status != VenueStatus.Published)
                    return new List<SubscriptionPlanDto>();

                query = query.Where(p => p.IsActive);
            }

            var plans = await query
                .OrderBy(p => p.Price)
                .ToListAsync();

            return plans.Select(MapPlanToDto).ToList();
        }

        // ==========================================
        // CUSTOMER SUBSCRIPTIONS
        // ==========================================

        public async Task<SubscriptionDto> SubscribeCustomerAsync(
            CreateSubscriptionDto dto)
        {
            var userId = GetCurrentUserId();

            var plan = await _context.SubscriptionPlans
                .Include(p => p.Venue)
                .FirstOrDefaultAsync(p =>
                    p.Id == dto.PlanId &&
                    p.IsActive);

            if (plan == null)
                throw new InvalidOperationException(
                    "Subscription plan not found or inactive.");

            if (plan.Venue.Status != VenueStatus.Published)
                throw new InvalidOperationException(
                    "This venue is not currently available.");

            if (plan.Price <= 0)
                throw new InvalidOperationException(
                    "Subscription plan price must be greater than zero.");

            var subscription = new CustomerSubscription
            {
                PlanId = plan.Id,
                CustomerId = userId,
                VenueId = plan.VenueId,
                Status = SubscriptionStatus.PendingPayment,
                StartsAt = null,
                ExpiresAt = null,
                RemainingUses = null,
                PricePaid = plan.Price,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _context.CustomerSubscriptions.AddAsync(subscription);
            await _context.SaveChangesAsync();

            return await GetMySubscriptionByIdAsync(subscription.Id)
                ?? throw new InvalidOperationException(
                    "Could not retrieve the created subscription.");
        }

        public async Task<List<SubscriptionDto>> GetCustomerSubscriptionsAsync()
        {
            var userId = GetCurrentUserId();

            var subscriptions = await _context.CustomerSubscriptions
                .AsNoTracking()
                .Include(s => s.Plan)
                .Include(s => s.Venue)
                .Include(s => s.QrTicket)
                .Where(s => s.CustomerId == userId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            return subscriptions
                .Select(MapSubscriptionToDto)
                .ToList();
        }
        public async Task<SubscriptionDto?> GetMySubscriptionByIdAsync(
            int subscriptionId)
        {
            var userId = GetCurrentUserId();

            var subscription = await _context.CustomerSubscriptions
                .AsNoTracking()
                .Include(s => s.Plan)
                .Include(s => s.Venue)
                .Include(s => s.QrTicket)
                .FirstOrDefaultAsync(s =>
                    s.Id == subscriptionId &&
                    s.CustomerId == userId);

            return subscription == null
                ? null
                : MapSubscriptionToDto(subscription);
        }

        // ==========================================
        // VALIDATION HELPERS
        // ==========================================

        private int GetCurrentUserId()
        {
            return _currentUser.UserId
                ?? throw new UnauthorizedAccessException(
                    "You must be logged in.");
        }

        private static void EnsureVenueOwner(
            int? ownerId,
            int currentUserId)
        {
            if (!ownerId.HasValue || ownerId.Value != currentUserId)
            {
                throw new UnauthorizedAccessException(
                    "Only the venue owner can manage subscription plans.");
            }
        }

        private async Task ValidateVenueOfferingAsync(
            int? offeringId,
            int venueId)
        {
            if (!offeringId.HasValue)
                return;

            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o =>
                    o.Id == offeringId.Value &&
                    o.VenueId == venueId &&
                    o.IsActive);

            if (offering == null)
            {
                throw new InvalidOperationException(
                    "The selected offering does not exist, is inactive, or does not belong to this venue.");
            }
        }

        private static void ValidatePlanData(
            string name,
            int planType,
            int? durationDays,
            int? totalUses,
            decimal price)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException(
                    "Subscription plan name is required.");

            if (name.Trim().Length > 150)
                throw new InvalidOperationException(
                    "Subscription plan name cannot exceed 150 characters.");

            if (price <= 0)
                throw new InvalidOperationException(
                    "Subscription plan price must be greater than zero.");

            if (!Enum.IsDefined(typeof(SubscriptionPlanType), planType))
                throw new InvalidOperationException(
                    "Invalid subscription plan type.");

            if (planType == (int)SubscriptionPlanType.Monthly)
            {
                if (!durationDays.HasValue || durationDays.Value <= 0)
                    throw new InvalidOperationException(
                        "Monthly plans require DurationDays greater than zero.");
            }
            else if (planType == (int)SubscriptionPlanType.VisitPack)
            {
                if (!totalUses.HasValue || totalUses.Value <= 0)
                    throw new InvalidOperationException(
                        "VisitPack plans require TotalUses greater than zero.");
            }
        }

        // ==========================================
        // DTO MAPPING
        // ==========================================

        private static SubscriptionPlanDto MapPlanToDto(
            SubscriptionPlan plan)
        {
            return new SubscriptionPlanDto
            {
                Id = plan.Id,
                VenueId = plan.VenueId,
                VenueOfferingId = plan.VenueOfferingId,
                Name = plan.Name,
                Description = plan.Description,
                PlanType = (int)plan.PlanType,
                DurationDays = plan.DurationDays,
                TotalUses = plan.TotalUses,
                Price = plan.Price,
                IsActive = plan.IsActive
            };
        }

        private static SubscriptionDto MapSubscriptionToDto(
            CustomerSubscription subscription)
        {
            return new SubscriptionDto
            {
                Id = subscription.Id,
                PlanId = subscription.PlanId,
                PlanName = subscription.Plan?.Name ?? string.Empty,
                VenueId = subscription.VenueId,
                VenueName = subscription.Venue?.Name ?? string.Empty,
                Status = subscription.Status.ToString(),
                StartsAt = subscription.StartsAt,
                ExpiresAt = subscription.ExpiresAt,
                RemainingUses = subscription.RemainingUses,
                PricePaid = subscription.PricePaid,
                QrTicketId = subscription.QrTicket?.Id
            };
        }

        // ==========================================
        // SUBSCRIPTION VALIDATION AND USAGE
        // ==========================================

        public async Task<bool> ValidateSubscriptionAsync(
            int subscriptionId,
            int venueId)
        {
            var now = DateTime.UtcNow;

            var subscription = await _context.CustomerSubscriptions
                .AsNoTracking()
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s =>
                    s.Id == subscriptionId &&
                    s.VenueId == venueId);

            if (subscription == null ||
                subscription.Status != SubscriptionStatus.Active ||
                !subscription.StartsAt.HasValue ||
                subscription.StartsAt.Value > now)
            {
                return false;
            }

            if (subscription.ExpiresAt.HasValue &&
                subscription.ExpiresAt.Value <= now)
            {
                subscription.Status = SubscriptionStatus.Expired;
                await _context.SaveChangesAsync();
                return false;
            }

            if (subscription.Plan.PlanType == SubscriptionPlanType.VisitPack &&
                (!subscription.RemainingUses.HasValue ||
                 subscription.RemainingUses.Value <= 0))
            {
                subscription.Status = SubscriptionStatus.Exhausted;
                await _context.SaveChangesAsync();
                return false;
            }

            return true;
        }

        public async Task<bool> ConsumeSubscriptionUseAsync(
            int subscriptionId,
            int venueId)
        {
            var now = DateTime.UtcNow;

            var subscription = await _context.CustomerSubscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s =>
                    s.Id == subscriptionId &&
                    s.VenueId == venueId);

            if (subscription == null ||
                subscription.Status != SubscriptionStatus.Active ||
                !subscription.StartsAt.HasValue ||
                subscription.StartsAt.Value > now)
            {
                return false;
            }

            if (subscription.ExpiresAt.HasValue &&
                subscription.ExpiresAt.Value <= now)
            {
                subscription.Status = SubscriptionStatus.Expired;
                await _context.SaveChangesAsync();
                return false;
            }

            // Monthly subscriptions do not consume visits.
            if (subscription.Plan.PlanType == SubscriptionPlanType.Monthly)
                return true;

            // VisitPack subscriptions consume one use per successful check-in.
            if (subscription.Plan.PlanType == SubscriptionPlanType.VisitPack)
            {
                if (!subscription.RemainingUses.HasValue ||
                    subscription.RemainingUses.Value <= 0)
                {
                    subscription.Status = SubscriptionStatus.Exhausted;
                    await _context.SaveChangesAsync();
                    return false;
                }

                subscription.RemainingUses--;

                if (subscription.RemainingUses == 0)
                {
                    subscription.Status = SubscriptionStatus.Exhausted;
                }

                try
                {
                    await _context.SaveChangesAsync();
                    return true;
                }
                catch (DbUpdateConcurrencyException)
                {
                    _context.ChangeTracker.Clear();
                    return false;
                }
            }

            return false;
        }
        public async Task<bool> CancelSubscriptionAsync(int subscriptionId)
        {
            var customerId = GetCurrentUserId();

            var subscription = await _context.CustomerSubscriptions
                .Include(s => s.Visits)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s =>
                    s.Id == subscriptionId &&
                    s.CustomerId == customerId);

            if (subscription == null)
                return false;

            if (subscription.Status != SubscriptionStatus.PendingPayment &&
                subscription.Status != SubscriptionStatus.Active)
            {
                return false;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            int? refundIdToProcess = null;
            try
            {
                if (!subscription.Visits.Any())
                {
                    var policy = await _venueCatalog.GetVenuePolicyAsync(subscription.VenueId);
                    var payment = subscription.Payments
                        .Where(p => (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded) &&
                                    p.Method == PaymentMethod.Online)
                        .OrderByDescending(p => p.PaidAt)
                        .FirstOrDefault();
                    if (policy != null && payment != null)
                    {
                        var refundPercent = policy.RefundPolicyType switch
                        {
                            RefundPolicyType.Full => 100m,
                            RefundPolicyType.Tiered => Math.Clamp(policy.PartialRefundPercent ?? 0m, 0m, 100m),
                            _ => 0m
                        };
                        var amount = decimal.Round(payment.Amount * refundPercent / 100m, 2);
                        if (amount > 0)
                        {
                            var refund = await _paymentService.Value.RefundPaymentAsync(
                                payment.Id,
                                amount,
                                "Unused subscription cancelled by customer.",
                                JsonSerializer.Serialize(new
                                {
                                    policy.RefundPolicyType,
                                    policy.FullRefundCutoffMinutes,
                                    policy.PartialRefundPercent,
                                    refundPercent,
                                    NoVisitsRecorded = true,
                                    CalculatedAtUtc = DateTime.UtcNow
                                }));
                            refundIdToProcess = refund.Id;
                        }
                    }
                }

                subscription.Status = SubscriptionStatus.Cancelled;
                subscription.CancelledAt = DateTime.UtcNow;

                foreach (var pendingPayment in subscription.Payments
                             .Where(p => p.Status == PaymentStatus.Pending))
                {
                    pendingPayment.Status = PaymentStatus.Cancelled;
                    pendingPayment.UpdatedAt = DateTime.UtcNow;
                    pendingPayment.UpdatedBy = customerId;
                }

                var activeQrTicketId = await _context.QrTickets
                    .Where(t => t.CustomerSubscriptionId == subscription.Id &&
                                t.Status == SmartVenue.Business.Enums.TicketStatus.Active)
                    .Select(t => (int?)t.Id)
                    .FirstOrDefaultAsync();
                if (activeQrTicketId.HasValue)
                    await _qrTicketService.RevokeQrTicketAsync(activeQrTicketId.Value);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            if (refundIdToProcess.HasValue)
            {
                try
                {
                    await _paymentService.Value.RetryRefundAsync(refundIdToProcess.Value);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Refund processing failed after subscription {SubscriptionId} was cancelled.", subscriptionId);
                }
            }

            return true;
        }
    }
}
