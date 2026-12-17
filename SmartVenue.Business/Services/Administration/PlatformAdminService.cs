using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.DTOs.Identity;
using SmartVenue.Business.Entities.Administration;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Business.Interfaces.Visits;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartVenue.Business.Services.Administration
{
    public sealed partial class PlatformAdminService : IPlatformAdminService
    {
        private const int MaxPageSize = 100;

        private readonly IAppDbContext _db;
        private readonly UserManager<ApplicationUser> _users;
        private readonly IUserManagementService _userManagement;
        private readonly IAuditService _audit;
        private readonly ICurrentUserService _currentUser;
        private readonly IReviewService _reviews;
        private readonly IBookingService _bookings;
        private readonly IPaymentService _payments;
        private readonly IVisitService _visits;
        private readonly IOccupancyService _occupancy;

        public PlatformAdminService(
            IAppDbContext db,
            UserManager<ApplicationUser> users,
            IUserManagementService userManagement,
            IAuditService audit,
            ICurrentUserService currentUser,
            IReviewService reviews,
            IBookingService bookings,
            IPaymentService payments,
            IVisitService visits,
            IOccupancyService occupancy)
        {
            _reviews = reviews;
            _bookings = bookings;
            _payments = payments;
            _visits = visits;
            _occupancy = occupancy;
            _db = db;
            _users = users;
            _userManagement = userManagement;
            _audit = audit;
            _currentUser = currentUser;
        }

        public async Task<IReadOnlyList<ChartSeriesDto>> GetPlatformSeriesAsync(int months = 6, CancellationToken ct = default)
        {
            months = Math.Clamp(months, 1, 24);
            var firstMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-(months - 1));

            var users = await _users.Users.AsNoTracking().Where(u => u.CreatedAt >= firstMonth).Select(u => u.CreatedAt).ToListAsync(ct);
            var venues = await _db.Venues.AsNoTracking().Where(v => v.CreatedAt >= firstMonth).Select(v => v.CreatedAt).ToListAsync(ct);
            var paid = await _db.PaymentTransactions.AsNoTracking()
                .Where(p => p.Status == PaymentStatus.Paid && p.PaidAt >= firstMonth)
                .Select(p => new { p.PaidAt, p.Amount }).ToListAsync(ct);

            var starts = Enumerable.Range(0, months).Select(i => firstMonth.AddMonths(i)).ToList();
            var labels = starts.Select(d => d.ToString("MMM yyyy", CultureInfo.InvariantCulture)).ToList();
            bool Same(DateTime? d, DateTime m) => d.HasValue && d.Value.Year == m.Year && d.Value.Month == m.Month;

            return new List<ChartSeriesDto>
            {
                new() { Name = "New users", Labels = labels, Values = starts.Select(m => (decimal)users.Count(d => Same(d, m))).ToList() },
                new() { Name = "New venues", Labels = labels, Values = starts.Select(m => (decimal)venues.Count(d => Same(d, m))).ToList() },
                new() { Name = "Paid revenue", Labels = labels, Values = starts.Select(m => paid.Where(p => Same(p.PaidAt, m)).Sum(p => p.Amount)).ToList() }
            };
        }

        // ------------------------------------------------------------------ statistics

        public async Task<PlatformStatisticsDto> GetPlatformStatisticsAsync(CancellationToken ct = default)
        {
            // Read-only admin aggregates (same approach as PlatformDashboardService in V1).
            var byRole = new Dictionary<string, int>();
            foreach (var role in AppRoles.All)
                byRole[role] = (await _users.GetUsersInRoleAsync(role)).Count;

            var bookingsByStatus = (await _db.Bookings.AsNoTracking()
                    .GroupBy(b => b.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToListAsync(ct))
                .ToDictionary(x => x.Status.ToString(), x => x.Count);

            var paidRevenue = await _db.PaymentTransactions.AsNoTracking()
                .Where(p => p.Status == PaymentStatus.Paid)
                .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

            var peopleInside = await _db.Visits.AsNoTracking()
                .Where(v => v.Status == VisitStatus.InProgress)
                .SumAsync(v => (int?)v.PartySize, ct) ?? 0;

            var contracted = await _db.Venues.CountAsync(v => v.IsContracted, ct);
            var totalVenues = await _db.Venues.CountAsync(ct);

            return new PlatformStatisticsDto
            {
                TotalUsers = await _users.Users.CountAsync(ct),
                ActiveUsers = await _users.Users.CountAsync(u => u.IsActive, ct),
                UsersByRole = byRole,

                TotalVenues = totalVenues,
                PublishedVenues = await _db.Venues.CountAsync(v => v.Status == VenueStatus.Published, ct),
                ContractedVenues = contracted,
                NonContractedVenues = totalVenues - contracted,

                PendingJoinRequests = await _db.VenueJoinRequests
                    .CountAsync(r => r.Status == VenueJoinRequestStatus.PendingReview, ct),

                TotalBookings = bookingsByStatus.Values.Sum(),
                BookingsByStatus = bookingsByStatus,

                ActiveSubscriptions = await _db.CustomerSubscriptions
                    .CountAsync(s => s.Status == SubscriptionStatus.Active, ct),
                PaidRevenue = paidRevenue,

                OpenSupportTickets = await _db.SupportTickets
                    .CountAsync(t => t.Status == SupportTicketStatus.Open || t.Status == SupportTicketStatus.Replied, ct),
                OpenReviewReports = await _db.ReviewReports
                    .CountAsync(r => r.Status == ReportStatus.Open, ct),

                PeopleInsideNow = peopleInside,
                GeneratedAtUtc = DateTime.UtcNow
            };
        }

        // ------------------------------------------------------------------ venues / users

        public async Task<PagedResultDto<PlatformVenueListItemDto>> GetAllPlatformVenuesAsync(
            PlatformVenueFilterDto filter, CancellationToken ct = default)
        {
            var page = Math.Max(1, filter.Page);
            var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);

            var query = _db.Venues.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var s = filter.Search.Trim();
                query = query.Where(v => v.Name.Contains(s) || v.Address.Contains(s));
            }
            if (!string.IsNullOrWhiteSpace(filter.City))
            {
                var c = filter.City.Trim();
                query = query.Where(v => v.City == c);
            }
            if (filter.Status.HasValue) query = query.Where(v => v.Status == filter.Status.Value);
            if (filter.IsContracted.HasValue) query = query.Where(v => v.IsContracted == filter.IsContracted.Value);

            var total = await query.CountAsync(ct);

            var items = await query
                .OrderByDescending(v => v.CreatedAt).ThenBy(v => v.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(v => new PlatformVenueListItemDto
                {
                    Id = v.Id,
                    Name = v.Name,
                    City = v.City,
                    VenueType = v.VenueType,
                    Status = v.Status,
                    IsContracted = v.IsContracted,
                    OwnerId = v.OwnerId,
                    OwnerName = v.Owner == null ? null : v.Owner.FullName,
                    TotalCapacity = v.TotalCapacity,
                    AverageRating = v.AverageRating,
                    ReviewCount = v.ReviewCount,
                    PartnershipStatus = v.Partnership == null ? (PartnershipStatus?)null : v.Partnership.Status,
                    CreatedAt = v.CreatedAt
                })
                .ToListAsync(ct);

            return new PagedResultDto<PlatformVenueListItemDto>
            {
                Items = items,
                TotalCount = total,
                Page = page,
                PageSize = pageSize
            };
        }

        public Task<PagedResultDto<UserDto>> GetAllPlatformUsersAsync(UserListFilterDto filter, CancellationToken ct = default)
            => _userManagement.GetAllUsersAsync(filter, ct);

        // ------------------------------------------------------------------ settings

        public async Task<IReadOnlyList<PlatformSettingDto>> GetPlatformSettingsAsync(CancellationToken ct = default)
            => await _db.PlatformSettings.AsNoTracking()
                .OrderBy(s => s.Key)
                .Select(s => new PlatformSettingDto
                {
                    Key = s.Key,
                    Value = s.Value,
                    ValueType = s.ValueType,
                    Description = s.Description,
                    UpdatedByUserId = s.UpdatedByUserId,
                    UpdatedAt = s.UpdatedAt
                })
                .ToListAsync(ct);

        public async Task<OperationResultDto<PlatformSettingDto>> UpdatePlatformSettingAsync(
            string key, string value, CancellationToken ct = default)
        {
            var setting = await _db.PlatformSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
            if (setting is null)
                return OperationResultDto<PlatformSettingDto>.Missing($"Setting '{key}' does not exist.");

            value = (value ?? string.Empty).Trim();

            var error = await ValidateSettingAsync(setting.Key, setting.ValueType, value, ct);
            if (error is not null)
                return OperationResultDto<PlatformSettingDto>.Failure(error);

            if (setting.Value == value)
                return OperationResultDto<PlatformSettingDto>.Success(ToDto(setting));

            var oldValue = setting.Value;
            setting.Value = value;
            setting.UpdatedByUserId = _currentUser.UserId;
            setting.UpdatedAt = DateTime.UtcNow;

            // The audit service saves, so the setting change and its log row commit in one SaveChanges.
            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.PlatformSettingUpdated,
                EntityType = nameof(PlatformSetting),
                EntityId = setting.Key,
                OldValues = new { Value = oldValue },
                NewValues = new { Value = value }
            }, ct);

            return OperationResultDto<PlatformSettingDto>.Success(ToDto(setting));
        }

        private async Task<string?> ValidateSettingAsync(string key, string valueType, string value, CancellationToken ct)
        {
            switch (valueType)
            {
                case "int":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) || i < 0)
                        return "Value must be a whole number (0 or more).";
                    break;
                case "decimal":
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) || d < 0)
                        return "Value must be a number (0 or more).";
                    break;
                case "bool":
                    if (!bool.TryParse(value, out _))
                        return "Value must be true or false.";
                    break;
            }

            switch (key)
            {
                case PlatformSettingKeys.CrowdedThresholdPercent:
                case PlatformSettingKeys.FullThresholdPercent:
                    {
                        var n = int.Parse(value, CultureInfo.InvariantCulture);
                        if (n is < 1 or > 100) return "Threshold must be between 1 and 100.";

                        var otherKey = key == PlatformSettingKeys.CrowdedThresholdPercent
                            ? PlatformSettingKeys.FullThresholdPercent
                            : PlatformSettingKeys.CrowdedThresholdPercent;
                        var otherRaw = await _db.PlatformSettings.AsNoTracking()
                            .Where(s => s.Key == otherKey).Select(s => s.Value).FirstOrDefaultAsync(ct);

                        if (int.TryParse(otherRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var other))
                        {
                            var crowded = key == PlatformSettingKeys.CrowdedThresholdPercent ? n : other;
                            var full = key == PlatformSettingKeys.FullThresholdPercent ? n : other;
                            if (crowded >= full) return "The Crowded threshold must be lower than the Full threshold.";
                        }
                        break;
                    }
                case PlatformSettingKeys.DefaultCommissionPercent:
                    if (decimal.Parse(value, CultureInfo.InvariantCulture) > 100) return "Commission cannot exceed 100%.";
                    break;
                case PlatformSettingKeys.DefaultHoldMinutes:
                case PlatformSettingKeys.DefaultWaitingListOfferMinutes:
                    {
                        var n = int.Parse(value, CultureInfo.InvariantCulture);
                        if (n is < 1 or > 1440) return "Minutes must be between 1 and 1440.";
                        break;
                    }
                case PlatformSettingKeys.ReviewEditWindowDays:
                    if (int.Parse(value, CultureInfo.InvariantCulture) > 365) return "Window cannot exceed 365 days.";
                    break;
            }

            return null;
        }

        private static PlatformSettingDto ToDto(PlatformSetting s) => new()
        {
            Key = s.Key,
            Value = s.Value,
            ValueType = s.ValueType,
            Description = s.Description,
            UpdatedByUserId = s.UpdatedByUserId,
            UpdatedAt = s.UpdatedAt
        };
    }
}
