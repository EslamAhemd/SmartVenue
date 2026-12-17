using SmartVenue.Business.Interfaces.Occupancy;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Visits
{
    public class OccupancyService : IOccupancyService
    {
        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueEmployeeService _employees;
        private readonly IAuditService _audit;
        private readonly Lazy<IOccupancyNotifier> _notifier;
        private readonly IPlatformSettingsReader? _settings;

        public OccupancyService(
            IAppDbContext db,
            ICurrentUserService currentUser,
            IVenueEmployeeService employees,
            IAuditService audit,
            Lazy<IOccupancyNotifier> notifier,
            IPlatformSettingsReader? settings = null)
        {
            _db = db;
            _currentUser = currentUser;
            _employees = employees;
            _audit = audit;
            _notifier = notifier;
            _settings = settings;
        }

        public async Task<int> GetCurrentOccupancyAsync(int venueId)
        {
            return await _db.Visits
                .AsNoTracking()
                .Where(v => v.VenueId == venueId && v.Status == VisitStatus.InProgress)
                .SumAsync(v => (int?)v.PartySize) ?? 0;
        }

        public async Task<Dictionary<int, int>> GetOccupancyForVenuesAsync(
            IReadOnlyCollection<int> venueIds)
        {
            if (venueIds.Count == 0)
                return new Dictionary<int, int>();

            var ids = venueIds.ToList();

            return await _db.Visits
                .AsNoTracking()
                .Where(v => ids.Contains(v.VenueId) && v.Status == VisitStatus.InProgress)
                .GroupBy(v => v.VenueId)
                .Select(g => new { VenueId = g.Key, Count = g.Sum(v => v.PartySize) })
                .ToDictionaryAsync(x => x.VenueId, x => x.Count);
        }

        public async Task<IReadOnlyList<OccupancyHistoryDto>> GetOccupancyHistoryAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null,
            int take = 100)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("User is not logged in.");

            if (!await _employees.HasPermissionAsync(userId, venueId, "CanScanTickets") &&
                !await _employees.HasPermissionAsync(userId, venueId, "CanAdjustOccupancy"))
            {
                throw new UnauthorizedAccessException(
                    "You are not allowed to view the occupancy history of this venue.");
            }

            var query = _db.OccupancyRecords
                .AsNoTracking()
                .Where(r => r.VenueId == venueId);

            if (from.HasValue)
                query = query.Where(r => r.RecordedAt >= from.Value);

            if (to.HasValue)
                query = query.Where(r => r.RecordedAt <= to.Value);

            return await query
                .OrderByDescending(r => r.RecordedAt)
                .ThenByDescending(r => r.Id)
                .Take(Math.Clamp(take, 1, 500))
                .Select(r => new OccupancyHistoryDto
                {
                    Id = r.Id,
                    VenueId = r.VenueId,
                    OccupancyCount = r.OccupancyCount,
                    Delta = r.Delta,
                    VisitId = r.VisitId,
                    RecordedAt = r.RecordedAt
                })
                .ToListAsync();
        }

        public async Task AdjustOccupancyAsync(AdjustOccupancyDto dto)
        {
            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            var userId = _currentUser.UserId.Value;

            if (dto.VenueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            if (dto.VisitId <= 0)
                throw new ArgumentException("Select the visit that must be closed.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                throw new ArgumentException("Adjustment reason is required.");

            // Checked in the Service: CanAdjustOccupancy (the owner holds it implicitly).
            if (!await _employees.HasPermissionAsync(userId, dto.VenueId, "CanAdjustOccupancy"))
                throw new UnauthorizedAccessException(
                    "You are not authorized to adjust occupancy.");

            await using var transaction = await _db.Database.BeginTransactionAsync();

            // Lock the same Venue row used by VisitService.
            var affectedRows = await _db.Venues
                .Where(x => x.Id == dto.VenueId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Name, x => x.Name));

            if (affectedRows == 0)
                throw new InvalidOperationException("Venue not found.");

            var visit = await _db.Visits
                .FirstOrDefaultAsync(v =>
                    v.Id == dto.VisitId &&
                    v.VenueId == dto.VenueId);

            if (visit == null)
                throw new InvalidOperationException("Visit not found in this venue.");

            if (visit.Status != VisitStatus.InProgress)
                throw new InvalidOperationException("This visit is already closed.");

            var previousCount = await _db.Visits
                .Where(v => v.VenueId == dto.VenueId && v.Status == VisitStatus.InProgress)
                .SumAsync(v => (int?)v.PartySize) ?? 0;

            var newCount = previousCount - visit.PartySize;

            if (newCount < 0)
                throw new InvalidOperationException("Occupancy data is inconsistent.");

            var now = DateTime.UtcNow;
            var reason = dto.Reason.Trim();

            var employeeId = await _db.VenueEmployees
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.VenueId == dto.VenueId && e.IsActive)
                .Select(e => (int?)e.Id)
                .FirstOrDefaultAsync();

            // The adjustment is made by CLOSING the visit: the number stays the sum of open visits.
            visit.Status = VisitStatus.Completed;
            visit.CheckOutAt = now;
            visit.CheckedOutByEmployeeId = employeeId;
            visit.ExitMethod = ExitMethod.StaffAdjustment;
            visit.UpdatedAt = now;
            visit.UpdatedBy = userId;

            _db.OccupancyRecords.Add(new OccupancyRecord
            {
                VenueId = dto.VenueId,
                VisitId = visit.Id,
                OccupancyCount = newCount,
                Delta = -visit.PartySize,
                RecordedAt = now,
                CreatedAt = now,
                CreatedBy = userId
            });

            _db.OccupancyAdjustments.Add(new OccupancyAdjustment
            {
                VenueId = dto.VenueId,
                VisitId = visit.Id,
                AdjustedByUserId = userId,
                Delta = -visit.PartySize,
                PreviousCount = previousCount,
                NewCount = newCount,
                Reason = reason,
                CreatedAt = now,
                CreatedBy = userId
            });

            await _db.SaveChangesAsync();

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.OccupancyAdjusted,
                EntityType = nameof(Visit),
                EntityId = visit.Id.ToString(),
                VenueId = dto.VenueId,
                OldValues = new { Occupancy = previousCount },
                NewValues = new { Occupancy = newCount, Reason = reason },
                ActorUserId = userId
            });

            await transaction.CommitAsync();
            await _notifier.Value.PublishAsync(dto.VenueId);
        }

        public async Task<string> GetOccupancyStatusAsync(int venueId)
        {
            var map = await GetOccupancyStatusesAsync(new[] { venueId });
            return map.GetValueOrDefault(venueId, "Available");
        }

        public async Task<Dictionary<int, string>> GetOccupancyStatusesAsync(IReadOnlyCollection<int> venueIds)
        {
            var result = new Dictionary<int, string>();
            if (venueIds == null || venueIds.Count == 0)
                return result;

            var distinctIds = venueIds.Distinct().ToList();
            var capacities = await _db.Venues
                .AsNoTracking()
                .Where(v => distinctIds.Contains(v.Id))
                .Select(v => new { v.Id, v.TotalCapacity })
                .ToDictionaryAsync(v => v.Id, v => v.TotalCapacity);

            var occupancies = await GetOccupancyForVenuesAsync(distinctIds);
            var crowdedThreshold = _settings != null
                ? await _settings.GetIntAsync(PlatformSettingKeys.CrowdedThresholdPercent, 70)
                : 70;
            var fullThreshold = _settings != null
                ? await _settings.GetIntAsync(PlatformSettingKeys.FullThresholdPercent, 90)
                : 90;

            foreach (var id in distinctIds)
            {
                var capacity = capacities.GetValueOrDefault(id, 0);
                var current = occupancies.GetValueOrDefault(id, 0);
                result[id] = ClassifyStatus(current, capacity, crowdedThreshold, fullThreshold);
            }

            return result;
        }

        public async Task<IReadOnlyList<PeakHourDto>> GetPeakHoursAsync(int venueId, DateTime from, DateTime to)
        {
            if (from >= to)
                throw new ArgumentException("The start date must be earlier than the end date.");

            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("User is not logged in.");

            if (!await _employees.HasPermissionAsync(userId, venueId, "CanScanTickets"))
                throw new UnauthorizedAccessException("You are not allowed to view this venue's statistics.");

            var checkIns = await _db.Visits
                .AsNoTracking()
                .Where(v => v.VenueId == venueId && v.CheckInAt >= from && v.CheckInAt < to)
                .Select(v => v.CheckInAt)
                .ToListAsync();

            return checkIns
                .GroupBy(d => new { d.Hour, d.DayOfWeek })
                .Select(g => new PeakHourDto
                {
                    Hour = g.Key.Hour,
                    DayOfWeek = (int)g.Key.DayOfWeek,
                    DayName = g.Key.DayOfWeek.ToString(),
                    VisitCount = g.Count()
                })
                .OrderByDescending(x => x.VisitCount)
                .ThenBy(x => x.DayOfWeek)
                .ThenBy(x => x.Hour)
                .ToList();
        }

        private static string ClassifyStatus(int currentOccupancy, int totalCapacity, int crowdedPct, int fullPct)
        {
            if (totalCapacity <= 0)
                return "Available";

            var pct = (int)Math.Round((double)currentOccupancy / totalCapacity * 100);
            if (pct >= fullPct || currentOccupancy >= totalCapacity)
                return "Full";
            if (pct >= crowdedPct)
                return "Crowded";
            return "Available";
        }
    }
}
