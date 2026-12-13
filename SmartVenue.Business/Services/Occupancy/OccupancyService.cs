
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Occupancy;
using System.Globalization;

namespace SmartVenue.Business.Services.Occupancy
{
    public class OccupancyService : IOccupancyService
    {
        private readonly IAppDbContext _db;

        public OccupancyService(IAppDbContext db)
        {
            _db = db;
        }

        public async Task<OccupancyStatusDto> GetOccupancyStatusAsync(
            int venueId,
            CancellationToken ct = default)
        {
            if (venueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            var venue = await _db.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId)
                .Select(v => new
                {
                    v.Id,
                    v.TotalCapacity
                })
                .FirstOrDefaultAsync(ct);

            if (venue == null)
                throw new InvalidOperationException("Venue not found.");

            var currentOccupancy = await _db.OccupancyRecords
                .AsNoTracking()
                .Where(x => x.VenueId == venueId)
                .OrderByDescending(x => x.RecordedAt)
                .ThenByDescending(x => x.Id)
                .Select(x => (int?)x.OccupancyCount)
                .FirstOrDefaultAsync(ct) ?? 0;

            var settings = await _db.PlatformSettings
                .AsNoTracking()
                .Where(s =>
                    s.Key == PlatformSettingKeys.CrowdedThresholdPercent ||
                    s.Key == PlatformSettingKeys.FullThresholdPercent)
                .ToDictionaryAsync(s => s.Key, s => s.Value, ct);

            if (!settings.TryGetValue(
                    PlatformSettingKeys.CrowdedThresholdPercent, out var crowdedRaw) ||
                !settings.TryGetValue(
                    PlatformSettingKeys.FullThresholdPercent, out var fullRaw))
            {
                throw new InvalidOperationException(
                    "Occupancy thresholds are not configured.");
            }

            if (!int.TryParse(crowdedRaw, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var crowdedThreshold) ||
                !int.TryParse(fullRaw, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var fullThreshold))
            {
                throw new InvalidOperationException(
                    "Occupancy thresholds have invalid values.");
            }

            if (venue.TotalCapacity <= 0)
                throw new InvalidOperationException(
                    "Venue capacity must be greater than zero.");

            var percentage =
                (double)currentOccupancy / venue.TotalCapacity * 100;

            var status = percentage >= fullThreshold
                ? OccupancyStatus.Full
                : percentage >= crowdedThreshold
                    ? OccupancyStatus.Crowded
                    : OccupancyStatus.Available;

            return new OccupancyStatusDto
            {
                VenueId = venue.Id,
                CurrentOccupancy = currentOccupancy,
                TotalCapacity = venue.TotalCapacity,
                OccupancyPercentage = Math.Round(percentage, 2),
                Status = status
            };
        }


        public async Task<IReadOnlyList<PeakHourDto>> GetPeakHoursAsync(
            int venueId,
            DateTime from,
            DateTime to,
            CancellationToken ct = default)
        {
            if (venueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            if (from >= to)
                throw new ArgumentException(
                    "The start date must be earlier than the end date.");

            var visits = await _db.Visits
                .AsNoTracking()
                .Where(v =>
                    v.VenueId == venueId &&
                    v.CheckInAt >= from &&
                    v.CheckInAt < to)
                .Select(v => v.CheckInAt)
                .ToListAsync(ct);

            return visits
                .GroupBy(date => new
                {
                    date.Hour,
                    date.DayOfWeek
                })
                .Select(group => new PeakHourDto
                {
                    Hour = group.Key.Hour,
                    DayOfWeek = (int)group.Key.DayOfWeek,
                    DayName = group.Key.DayOfWeek.ToString(),
                    VisitCount = group.Count()
                })
                .OrderByDescending(x => x.VisitCount)
                .ThenBy(x => x.DayOfWeek)
                .ThenBy(x => x.Hour)
                .ToList();
        }

    }
}
