
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Occupancy;

namespace SmartVenue.Business.Services.Venues
{
    public class OccupancyAdjustmentService : IOccupancyAdjustmentService
    {
        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly IOccupancyNotifier _occupancyNotifier;

        public OccupancyAdjustmentService(
            IAppDbContext db,
            ICurrentUserService currentUser,
            IOccupancyNotifier occupancyNotifier)
        {
            _db = db;
            _currentUser = currentUser;
            _occupancyNotifier = occupancyNotifier;
        }

        public async Task AdjustOccupancyAsync(AdjustOccupancyDto dto)
        {
            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            if (dto.VenueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            if (dto.Delta == 0)
                throw new ArgumentException("Adjustment cannot be zero.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                throw new ArgumentException("Adjustment reason is required.");

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            // Lock the same Venue row used by VisitService.
            await LockVenueAsync(dto.VenueId);

            var venue = await _db.Venues
                .FirstOrDefaultAsync(x => x.Id == dto.VenueId);

            if (venue == null)
                throw new InvalidOperationException("Venue not found.");

            // Owner can adjust occupancy directly.
            var isOwner = venue.OwnerId == _currentUser.UserId.Value;

            if (!isOwner)
            {
                var employee = await _db.VenueEmployees
                    .FirstOrDefaultAsync(x =>
                        x.UserId == _currentUser.UserId.Value &&
                        x.VenueId == dto.VenueId &&
                        x.IsActive &&
                        x.CanAdjustOccupancy);

                if (employee == null)
                    throw new UnauthorizedAccessException(
                        "You are not authorized to adjust occupancy.");
            }

            var previousCount =
                await GetLatestOccupancyInternalAsync(dto.VenueId);

            var newCount = previousCount + dto.Delta;

            if (newCount < 0)
                throw new InvalidOperationException(
                    "Occupancy cannot be less than zero.");

            if (newCount > venue.TotalCapacity)
                throw new InvalidOperationException(
                    "Venue capacity would be exceeded.");

            var now = DateTime.UtcNow;

            var adjustment = new OccupancyAdjustment
            {
                VenueId = dto.VenueId,
                AdjustedByUserId = _currentUser.UserId.Value,
                Delta = dto.Delta,
                PreviousCount = previousCount,
                NewCount = newCount,
                Reason = dto.Reason.Trim()
            };

            var occupancyRecord = new OccupancyRecord
            {
                VenueId = dto.VenueId,
                OccupancyCount = newCount,
                Delta = dto.Delta,
                VisitId = null,
                RecordedAt = now
            };

            _db.OccupancyAdjustments.Add(adjustment);
            _db.OccupancyRecords.Add(occupancyRecord);

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            // Notify connected venue staff after successful commit.
            await _occupancyNotifier.PublishAsync(dto.VenueId);
        }

        private async Task LockVenueAsync(int venueId)
        {
            // Same locking strategy used by VisitService.
            var affectedRows = await _db.Venues
                .Where(x => x.Id == venueId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Name, x => x.Name));

            if (affectedRows == 0)
                throw new InvalidOperationException("Venue not found.");
        }

        private async Task<int> GetLatestOccupancyInternalAsync(int venueId)
        {
            var latestOccupancy = await _db.OccupancyRecords
                .Where(x => x.VenueId == venueId)
                .OrderByDescending(x => x.RecordedAt)
                .ThenByDescending(x => x.Id)
                .Select(x => (int?)x.OccupancyCount)
                .FirstOrDefaultAsync();

            return latestOccupancy ?? 0;
        }
    }
}
