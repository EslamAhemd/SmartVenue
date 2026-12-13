using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Interfaces.Occupancy;

namespace SmartVenue.Business.Services.Visits
{
    public class VisitService : IVisitService
    {
        private readonly IAppDbContext _db;
        private readonly ICurrentUserService _currentUser;
        private readonly ISubscriptionService _subscriptionService;
        private readonly IOccupancyNotifier _occupancyNotifier;

        public VisitService(
            IAppDbContext db,
            ICurrentUserService currentUser,
            ISubscriptionService subscriptionService,
            IOccupancyNotifier occupancyNotifier)
        {
            _db = db;
            _currentUser = currentUser;
            _subscriptionService = subscriptionService;
            _occupancyNotifier = occupancyNotifier;
        }

        // ---------------- CHECK IN ----------------

        public async Task<VisitDto> CheckInAsync(CheckInDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
                throw new InvalidOperationException("QR token is required.");

            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            var userId = _currentUser.UserId.Value;

            var tokenHash = Convert.ToHexString(
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(dto.Token)));

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            var ticketLookup = await _db.QrTickets
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TicketCodeHash == tokenHash);

            if (ticketLookup == null)
                throw new InvalidOperationException("Invalid QR ticket.");

            await LockVenueAsync(ticketLookup.VenueId);

            var ticket = await _db.QrTickets
                .Include(x => x.Booking)
                    .ThenInclude(x => x.SessionOccurrence)
                .Include(x => x.CustomerSubscription)
                .FirstOrDefaultAsync(x => x.Id == ticketLookup.Id);

            if (ticket == null)
                throw new InvalidOperationException("QR ticket not found.");

            if (ticket.Status != TicketStatus.Active)
                throw new InvalidOperationException(
                    "QR ticket is not active or has already been used.");

            var now = DateTime.UtcNow;

            if (ticket.ExpiresAt.HasValue &&
                ticket.ExpiresAt.Value <= now)
            {
                throw new InvalidOperationException("QR ticket has expired.");
            }

            var isSubscription =
                ticket.TicketType == TicketType.Subscription;

            var booking = ticket.Booking;
            var subscription = ticket.CustomerSubscription;

            int venueId;
            int partySize;
            int? bookingId;
            int? sessionOccurrenceId;

            if (isSubscription)
            {
                if (subscription == null ||
                    ticket.CustomerSubscriptionId != subscription.Id ||
                    ticket.BookingId.HasValue)
                {
                    throw new InvalidOperationException(
                        "Invalid subscription QR ticket.");
                }

                if (subscription.VenueId != ticket.VenueId)
                    throw new InvalidOperationException(
                        "Subscription does not match the ticket venue.");

                var isValidSubscription =
                    await _subscriptionService.ValidateSubscriptionAsync(
                        subscription.Id,
                        ticket.VenueId);

                if (!isValidSubscription)
                {
                    throw new InvalidOperationException(
                        "Subscription is invalid, expired, inactive, or has no remaining uses.");
                }

                venueId = subscription.VenueId;
                partySize = 1;
                bookingId = null;
                sessionOccurrenceId = null;
            }
            else if (
                ticket.TicketType == TicketType.Booking ||
                ticket.TicketType == TicketType.WalkIn)
            {
                if (booking == null ||
                    ticket.BookingId != booking.Id ||
                    ticket.CustomerSubscriptionId.HasValue)
                {
                    throw new InvalidOperationException(
                        "Invalid booking QR ticket.");
                }

                if (booking.VenueId != ticket.VenueId)
                    throw new InvalidOperationException(
                        "Booking does not match the ticket venue.");

                if (booking.Status != BookingStatus.Confirmed)
                    throw new InvalidOperationException(
                        "Booking is not confirmed.");

                if (booking.TotalPeople <= 0)
                    throw new InvalidOperationException(
                        "Booking party size is invalid.");

                var occurrence = booking.SessionOccurrence;

                if (occurrence == null ||
                    occurrence.VenueId != booking.VenueId)
                {
                    throw new InvalidOperationException(
                        "Booking session does not match its venue.");
                }

                if (occurrence.Status != SessionOccurrenceStatus.Open)
                    throw new InvalidOperationException(
                        "This session is not open.");

                var localNow = DateTime.Now;

                if (localNow < occurrence.StartAt ||
                    localNow >= occurrence.EndAt)
                {
                    throw new InvalidOperationException(
                        "Check-in is allowed only during the session time.");
                }

                venueId = booking.VenueId;
                partySize = booking.TotalPeople;
                bookingId = booking.Id;
                sessionOccurrenceId = occurrence.Id;
            }
            else
            {
                throw new InvalidOperationException(
                    "Unsupported QR ticket type.");
            }

                venueId = booking.VenueId;
                partySize = booking.TotalPeople;
                bookingId = booking.Id;
                sessionOccurrenceId = occurrence.Id;
            }
            else
            {
                throw new InvalidOperationException(
                    "Unsupported QR ticket type.");
            }

            // Venue capacity (the Venue row is already locked by LockVenueAsync).
            var totalCapacity = await _db.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == venueId);

            if (!totalCapacity.HasValue)
                throw new InvalidOperationException("Venue not found.");

            var employee = await _db.VenueEmployees
                .FirstOrDefaultAsync(x =>
                    x.UserId == _currentUser.UserId.Value &&
                    x.VenueId == venueId &&
                    x.IsActive);

            if (employee == null)
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var alreadyCheckedIn = await _db.Visits.AnyAsync(x =>
                x.QrTicketId == ticket.Id &&
                x.Status == VisitStatus.InProgress);

            if (alreadyCheckedIn)
                throw new InvalidOperationException(
                    "This QR ticket already has an active visit.");

            var currentOccupancy =
                await GetLatestOccupancyInternalAsync(venueId);

            var newOccupancy = currentOccupancy + partySize;

            if (newOccupancy > totalCapacity.Value)
                throw new InvalidOperationException(
                    "Venue capacity would be exceeded.");

            var employeeId = await ResolveVenueEmployeeIdAsync(userId, venueId);

            var visit = new Visit
            {
                QrTicketId = ticket.Id,

                BookingId = bookingId,
                CustomerSubscriptionId = isSubscription
                    ? subscription!.Id
                    : null,

                VenueId = venueId,
                SessionOccurrenceId = sessionOccurrenceId,

                PartySize = partySize,
                Status = VisitStatus.InProgress,

                CheckInAt = now,
                CheckedInByEmployeeId = employeeId,
                EntryMethod = dto.EntryMethod,

                CreatedAt = now,
                CreatedBy = userId
            };

            _db.Visits.Add(visit);

            if (!isSubscription)
            {
                ticket.Status = TicketStatus.Used;
            }

            // Link the occupancy record to the new visit.
            // EF Core will insert the Visit first and use its generated ID.
            var occupancyRecord = new OccupancyRecord
            {
                VenueId = venueId,
                Visit = visit,
                OccupancyCount = newOccupancy,
                Delta = partySize,
                RecordedAt = now
            };

            _db.OccupancyRecords.Add(occupancyRecord);

            if (isSubscription)
            {
                var consumed = await _subscriptionService
                    .ConsumeSubscriptionUseAsync(
                        subscription!.Id,
                        venueId);

                if (!consumed)
                {
                    throw new InvalidOperationException(
                        "Could not consume the subscription use. Please try again.");
                }
            }

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            await _occupancyNotifier.PublishAsync(venueId);

            return MapToDto(visit);
        }

        // ---------------- CHECK OUT ----------------

        public async Task<VisitDto> CheckOutAsync(CheckOutDto dto)
        {
            if (!_currentUser.UserId.HasValue)
                throw new UnauthorizedAccessException("User is not logged in.");

            var userId = _currentUser.UserId.Value;

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            var visitLookup = await _db.Visits
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == dto.VisitId);

            if (visitLookup == null)
                throw new InvalidOperationException("Visit not found.");

            await EnsureCanScanAsync(userId, visitLookup.VenueId, EntryMethod.QrScan);

            await LockVenueAsync(visitLookup.VenueId);

            var visit = await _db.Visits
                .FirstOrDefaultAsync(x => x.Id == dto.VisitId);

            if (visit == null)
                throw new InvalidOperationException("Visit not found.");

            if (visit.Status != VisitStatus.InProgress)
                throw new InvalidOperationException(
                    "This visit is not active.");

            var currentOccupancy = await GetOpenOccupancyAsync(visit.VenueId);

            if (currentOccupancy < visit.PartySize)
                throw new InvalidOperationException(
                    "Occupancy data is inconsistent.");

            var now = DateTime.UtcNow;

            visit.Status = VisitStatus.Completed;
            visit.CheckOutAt = now;
            visit.CheckedOutByEmployeeId = await ResolveVenueEmployeeIdAsync(userId, visit.VenueId);
            visit.ExitMethod = ExitMethod.QrScan;
            visit.UpdatedAt = now;
            visit.UpdatedBy = userId;

            _db.OccupancyRecords.Add(new OccupancyRecord
            {
                VenueId = visit.VenueId,
                Visit = visit,
                OccupancyCount = newOccupancy,
                Delta = -visit.PartySize,
                RecordedAt = now,
                CreatedAt = now,
                CreatedBy = userId
            });

            await _db.SaveChangesAsync();

            await transaction.CommitAsync();

            await _occupancyNotifier.PublishAsync(visit.VenueId);

            return MapToDto(visit);
        }

        // ---------------- GET VISIT ----------------

        public async Task<VisitDto?> GetVisitByIdAsync(int visitId)
        {
            var visit = await _db.Visits
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == visitId);

            if (visit == null)
                return null;

            if (!await IsStaffOfVenueAsync(visit.VenueId))
                return null;

            return MapToDto(visit);
        }

        // ---------------- ACTIVE VISITS ----------------

        public async Task<IReadOnlyList<VisitDto>>
            GetActiveVisitsByVenueAsync(int venueId)
        {
            if (!await IsStaffOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var visits = await _db.Visits
                .AsNoTracking()
                .Where(x =>
                    x.VenueId == venueId &&
                    x.Status == VisitStatus.InProgress)
                .OrderByDescending(x => x.CheckInAt)
                .ToListAsync();

            return visits.Select(MapToDto).ToList();
        }

        public async Task<IReadOnlyList<VisitDto>> GetVenueVisitsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null)
        {
            if (!await IsStaffOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var query = _db.Visits
                .AsNoTracking()
                .Where(x => x.VenueId == venueId);

            if (from.HasValue)
                query = query.Where(x => x.CheckInAt >= from.Value);

            if (to.HasValue)
                query = query.Where(x => x.CheckInAt <= to.Value);

            var visits = await query
                .OrderByDescending(x => x.CheckInAt)
                .ToListAsync();

            return visits.Select(MapToDto).ToList();
        }

        // ---------------- CURRENT OCCUPANCY ----------------

        public async Task<int> GetCurrentOccupancyAsync(int venueId)
        {
            if (!await IsStaffOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            return await GetOpenOccupancyAsync(venueId);
        }

        // ---------------- VENUE CAPACITY ----------------

        public async Task<int> GetVenueCapacityAsync(int venueId)
        {
            if (venueId <= 0)
                throw new ArgumentException("Invalid venue ID.");

            if (!await IsStaffOfVenueAsync(venueId))
                throw new UnauthorizedAccessException(
                    "You are not an active employee of this venue.");

            var capacity = await _db.Venues
                .Where(x => x.Id == venueId)
                .Select(x => (int?)x.TotalCapacity)
                .FirstOrDefaultAsync();

            if (!capacity.HasValue)
                throw new InvalidOperationException("Venue not found.");

            return capacity.Value;
        }

        // ---------------- CONTRACTS FOR OTHER MODULES ----------------

        public async Task<bool> HasCompletedVisitAsync(
            int customerId,
            int venueId,
            int visitId)
        {
            return await _db.Visits
                .AsNoTracking()
                .AnyAsync(v =>
                    v.Id == visitId &&
                    v.VenueId == venueId &&
                    v.Status == VisitStatus.Completed &&
                    ((v.Booking != null && v.Booking.CustomerId == customerId) ||
                     (v.CustomerSubscription != null &&
                      v.CustomerSubscription.CustomerId == customerId)));
        }

        public async Task<VisitStatsDto> GetVisitStatsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null)
        {
            var userId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("User is not logged in.");

            var allowed =
                _currentUser.IsInRole(AppRoles.PlatformAdmin) ||
                await _employees.HasPermissionAsync(userId, venueId, "CanScanTickets");

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You are not allowed to view visit statistics for this venue.");

            var query = _db.Visits
                .AsNoTracking()
                .Where(v => v.VenueId == venueId);

            if (from.HasValue)
                query = query.Where(v => v.CheckInAt >= from.Value);

            if (to.HasValue)
                query = query.Where(v => v.CheckInAt <= to.Value);

            var total = await query.CountAsync();

            var subscriptionVisits = await query
                .CountAsync(v => v.CustomerSubscriptionId != null);

            var average = total == 0
                ? 0d
                : await query.AverageAsync(v => (double)v.PartySize);

            return new VisitStatsDto
            {
                VenueId = venueId,
                TotalVisits = total,
                SubscriptionVisits = subscriptionVisits,
                AveragePartySize = Math.Round(average, 2)
            };
        }

        // ---------------- HELPERS ----------------

        private async Task EnsureCanScanAsync(
            int userId,
            int venueId,
            EntryMethod entryMethod)
        {
            var allowed = await _employees.HasPermissionAsync(
                userId, venueId, "CanScanTickets");

            if (!allowed && entryMethod == EntryMethod.WalkIn)
            {
                allowed = await _employees.HasPermissionAsync(
                    userId, venueId, "CanRegisterWalkIn");
            }

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You are not allowed to scan tickets for this venue.");
        }

        private async Task LockVenueAsync(int venueId)
        {
            var affectedRows = await _db.Venues
                .Where(x => x.Id == venueId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(x => x.Name, x => x.Name));

            if (affectedRows == 0)
                throw new InvalidOperationException("Venue not found.");
        }

        private async Task<bool> IsStaffOfVenueAsync(int venueId)
        {
            if (!_currentUser.UserId.HasValue)
                return false;

            return await _employees.HasPermissionAsync(
                _currentUser.UserId.Value, venueId, "CanScanTickets");
        }

        private async Task<int?> ResolveVenueEmployeeIdAsync(int userId, int venueId)
        {
            return await _db.VenueEmployees
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.VenueId == venueId && e.IsActive)
                .Select(e => (int?)e.Id)
                .FirstOrDefaultAsync();
        }

        private async Task<int> GetOpenOccupancyAsync(int venueId)
        {
            return await _db.Visits
                .Where(x =>
                    x.VenueId == venueId &&
                    x.Status == VisitStatus.InProgress)
                .SumAsync(x => (int?)x.PartySize) ?? 0;
        }

        private static VisitDto MapToDto(Visit visit)
        {
            return new VisitDto
            {
                Id = visit.Id,
                BookingId = visit.BookingId,
                VenueId = visit.VenueId,
                SessionOccurrenceId = visit.SessionOccurrenceId,
                PartySize = visit.PartySize,
                Status = visit.Status,
                CheckInAt = visit.CheckInAt,
                CheckOutAt = visit.CheckOutAt,
                CheckedInByEmployeeId = visit.CheckedInByEmployeeId,
                CheckedOutByEmployeeId = visit.CheckedOutByEmployeeId,
                EntryMethod = visit.EntryMethod,
                ExitMethod = visit.ExitMethod
            };
        }
    }
}
