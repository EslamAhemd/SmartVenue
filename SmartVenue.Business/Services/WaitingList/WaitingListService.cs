using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.WaitingList;
using SmartVenue.Business.Entities.WaitingList;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.WaitingList;

namespace SmartVenue.Business.Services.WaitingList
{
    public class WaitingListService : IWaitingListService
    {
        private const int FallbackOfferMinutes = 10;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly INotificationService _notifications;
        private readonly IBookingService _bookingService;
        private readonly IVenueSessionService _sessionService;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly IPlatformSettingsReader _settings;

        // Re-entrancy guard: Process -> CreateBooking / CancelBooking -> Process must not loop.
        private readonly HashSet<int> _processing = new();

        public WaitingListService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            INotificationService notifications,
            IBookingService bookingService,
            IVenueSessionService sessionService,
            IVenueCatalogService venueCatalog,
            IPlatformSettingsReader settings)
        {
            _context = context;
            _currentUser = currentUser;
            _notifications = notifications;
            _bookingService = bookingService;
            _sessionService = sessionService;
            _venueCatalog = venueCatalog;
            _settings = settings;
        }

        // ---------------- JOIN ----------------

        public async Task<WaitingListEntryDto> JoinWaitingListAsync(
            JoinWaitingListDto dto)
        {
            var userId = RequireUserId();

            if (dto.PartySize < 1)
                throw new Exception("Party size must be at least 1.");

            var occurrence = await _sessionService
                .GetSessionOccurrenceByIdAsync(dto.SessionOccurrenceId);

            if (occurrence == null)
                throw new Exception("Session not found.");

            if (occurrence.Status != SessionOccurrenceStatus.Open)
                throw new Exception("This session is not open.");

            if (occurrence.StartAt <= DateTime.UtcNow)
                throw new Exception("This session has already started.");

            var policy = await _venueCatalog.GetVenuePolicyAsync(occurrence.VenueId);

            if (policy != null && dto.PartySize > policy.MaxPartySize)
                throw new Exception("Party size exceeds the venue limit.");

            // Waiting list is only for sessions that cannot fit the party.
            // (Seats held for other offers are already inside ReservedCount.)
            // GetAvailableCapacityAsync also expires stale holds first (lazy expiry).
            var available = await _bookingService.GetAvailableCapacityAsync(occurrence.Id);
            if (available >= dto.PartySize)
                throw new Exception("Seats are available. Please book directly.");

            var alreadyWaiting = await _context.WaitingListEntries.AnyAsync(e =>
                e.SessionOccurrenceId == occurrence.Id &&
                e.CustomerId == userId &&
                (e.Status == WaitingListStatus.Waiting ||
                 e.Status == WaitingListStatus.Notified));

            if (alreadyWaiting)
                throw new Exception(
                    "You are already on the waiting list for this session.");

            var entry = new WaitingListEntry
            {
                VenueId = occurrence.VenueId,
                SessionOccurrenceId = occurrence.Id,
                CustomerId = userId,
                PartySize = dto.PartySize,
                Status = WaitingListStatus.Waiting,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _context.WaitingListEntries.AddAsync(entry);
            await _context.SaveChangesAsync();

            return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
        }

        // ---------------- LEAVE ----------------

        public async Task<bool> LeaveWaitingListAsync(int entryId)
        {
            var userId = RequireUserId();

            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                return false;

            if (entry.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only leave your own waiting list request.");

            if (entry.Status != WaitingListStatus.Waiting &&
                entry.Status != WaitingListStatus.Notified)
                throw new Exception("This request is no longer active.");

            var wasNotified = entry.Status == WaitingListStatus.Notified;

            entry.Status = WaitingListStatus.Cancelled;
            await _context.SaveChangesAsync();

            if (wasNotified)
            {
                await ReleaseHoldAsync(entry);
                await ProcessAvailableCapacityAsync(entry.SessionOccurrenceId);
            }

            return true;
        }

        // ---------------- MY REQUESTS ----------------

        public async Task<List<WaitingListEntryDto>> GetWaitingListAsync()
        {
            var userId = RequireUserId();

            var entries = await _context.WaitingListEntries
                .AsNoTracking()
                .Where(e => e.CustomerId == userId)
                .OrderByDescending(e => e.CreatedAt)
                .ToListAsync();

            return await MapAsync(entries);
        }

        // ---------------- PROCESS ----------------
        // Called by BookingService / PaymentService after a cancellation or an expired Hold.

        public async Task ProcessAvailableCapacityAsync(int sessionOccurrenceId)
        {
            if (!_processing.Add(sessionOccurrenceId))
                return;

            try
            {
                // Offers that were not accepted in time pass the chance to the next person.
                await ExpireStaleOffersAsync(sessionOccurrenceId);

                var occurrence = await _sessionService
                    .GetSessionOccurrenceByIdAsync(sessionOccurrenceId);

                if (occurrence == null ||
                    occurrence.Status != SessionOccurrenceStatus.Open ||
                    occurrence.StartAt <= DateTime.UtcNow)
                    return;

                // A Hold is a real Pending booking, so its seats are already inside ReservedCount.
                // Nothing else must be subtracted here (that would count them twice).
                var available = await _bookingService.GetAvailableCapacityAsync(sessionOccurrenceId);

                if (available <= 0)
                    return;

                // Oldest first; a party that does not fit keeps its place.
                var waiting = await _context.WaitingListEntries
                    .Where(e => e.SessionOccurrenceId == sessionOccurrenceId &&
                                e.Status == WaitingListStatus.Waiting)
                    .OrderBy(e => e.CreatedAt)
                    .ThenBy(e => e.Id)
                    .ToListAsync();

                foreach (var entry in waiting)
                {
                    if (entry.PartySize > available)
                        continue;

                    try
                    {
                        await SendWaitingListOfferAsync(entry.Id);
                        available -= entry.PartySize;
                    }
                    catch (InvalidOperationException)
                    {
                        // This customer cannot hold the seats right now (e.g. party limit).
                        // He keeps his place; the next one is tried.
                        _context.ChangeTracker.Clear();
                    }

                    if (available <= 0)
                        break;
                }
            }
            finally
            {
                _processing.Remove(sessionOccurrenceId);
            }
        }

        // ---------------- OFFER ----------------
        // System-called only: do not expose this through a controller.

        public async Task<WaitingListEntryDto> SendWaitingListOfferAsync(
            int entryId)
        {
            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                throw new Exception("Waiting list request not found.");

            if (entry.Status != WaitingListStatus.Waiting)
                throw new Exception("This request is not waiting.");

            var occurrence = await _sessionService
                .GetSessionOccurrenceByIdAsync(entry.SessionOccurrenceId)
                ?? throw new InvalidOperationException("Session not found.");

            // The offer lasts WaitingListOfferMinutes of the venue policy, else the platform default.
            var policy = await _venueCatalog.GetVenuePolicyAsync(entry.VenueId);
            var offerMinutes = policy is { WaitingListOfferMinutes: > 0 }
                ? policy.WaitingListOfferMinutes
                : await _settings.GetIntAsync(
                    PlatformSettingKeys.DefaultWaitingListOfferMinutes,
                    FallbackOfferMinutes);

            // The Hold is a real Pending booking created through IBookingService, so the seats are
            // protected by the same Transaction + RowVersion rules. The cheapest active ticket type is
            // used; the customer can still change the tickets of the hold before paying.
            var ticketType = occurrence.TicketTypes
                .Where(t => t.IsActive)
                .OrderBy(t => t.Price)
                .FirstOrDefault()
                ?? throw new InvalidOperationException("The session has no active ticket type.");

            var hold = await _bookingService.CreateBookingAsync(
                entry.CustomerId,
                new CreateBookingDto
                {
                    VenueId = entry.VenueId,
                    VenueOfferingId = occurrence.VenueOfferingId,
                    SessionOccurrenceId = entry.SessionOccurrenceId,
                    Items = new List<CreateBookingItemDto>
                    {
                        new()
                        {
                            SessionTicketTypeId = ticketType.Id,
                            Quantity = entry.PartySize
                        }
                    },
                    HoldMinutesOverride = offerMinutes
                });

            var now = DateTime.UtcNow;

            entry.Status = WaitingListStatus.Notified;
            entry.HeldBookingId = hold.BookingId;
            entry.NotifiedAt = now;
            entry.OfferExpiresAt = hold.HoldExpiresAt ?? now.AddMinutes(offerMinutes);
            entry.UpdatedAt = now;
            await _context.SaveChangesAsync();

            await _notifications.SendNotificationAsync(new SendNotificationDto
            {
                UserId = entry.CustomerId,
                Type = NotificationType.WaitingListOffer,
                Title = "A seat is available",
                Message = $"A seat opened up. Please confirm within {offerMinutes} minutes.",
                RelatedEntityType = "WaitingListEntry",
                RelatedEntityId = entry.Id
            });

            return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
        }

        public async Task<WaitingListEntryDto> AcceptWaitingListOfferAsync(
            int entryId)
        {
            var userId = RequireUserId();

            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null)
                throw new Exception("Waiting list request not found.");

            if (entry.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only accept your own offer.");

            if (entry.Status != WaitingListStatus.Notified || !entry.HeldBookingId.HasValue)
                throw new Exception("There is no active offer for this request.");

            if (entry.OfferExpiresAt.HasValue &&
                entry.OfferExpiresAt.Value <= DateTime.UtcNow)
            {
                await ExpireWaitingListOfferAsync(entry.Id);
                throw new Exception("The offer has expired.");
            }

            var held = await _bookingService.GetBookingByIdAsync(entry.HeldBookingId.Value);

            if (held == null ||
                !string.Equals(held.Status, nameof(BookingStatus.Pending), StringComparison.OrdinalIgnoreCase))
            {
                await ExpireWaitingListOfferAsync(entry.Id);
                throw new Exception("The offer is no longer available.");
            }

            var policy = await _venueCatalog.GetVenuePolicyAsync(entry.VenueId);
            var mustPay = policy?.RequiresPayment == true && held.TotalAmount > 0;

            // Free hold: confirm it now (QR + notification are issued by the booking service).
            // Paid hold: the customer finishes through the normal payment page using HeldBookingId;
            // the hold keeps the seats until the offer deadline.
            if (!mustPay)
            {
                var confirmed = await _bookingService.ChangeBookingStatusAsync(
                    held.BookingId,
                    BookingStatus.Confirmed,
                    userId,
                    "Waiting list offer accepted");

                if (!confirmed)
                    throw new Exception("The offer could not be confirmed. Please try again.");
            }

            entry.Status = WaitingListStatus.Accepted;
            entry.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (await MapAsync(new List<WaitingListEntry> { entry }))[0];
        }

        public async Task ExpireWaitingListOfferAsync(int entryId)
        {
            var entry = await _context.WaitingListEntries
                .FirstOrDefaultAsync(e => e.Id == entryId);

            if (entry == null || entry.Status != WaitingListStatus.Notified)
                return;

            await ExpireEntryAsync(entry);
            await ProcessAvailableCapacityAsync(entry.SessionOccurrenceId);
        }

        public async Task ExpireAllStaleOffersAsync()
        {
            var now = DateTime.UtcNow;

            var staleIds = await _context.WaitingListEntries
                .AsNoTracking()
                .Where(e => e.Status == WaitingListStatus.Notified &&
                            e.OfferExpiresAt != null &&
                            e.OfferExpiresAt <= now)
                .OrderBy(e => e.OfferExpiresAt)
                .Select(e => e.Id)
                .Take(50)
                .ToListAsync();

            var errors = new List<Exception>();

            foreach (var id in staleIds)
            {
                try
                {
                    await ExpireWaitingListOfferAsync(id);
                }
                catch (Exception ex)
                {
                    errors.Add(ex);
                }
            }

            if (errors.Count > 0)
                throw new AggregateException(
                    "Some waiting list offers could not be expired.", errors);
        }


        // ---------------- helpers ----------------

        private int RequireUserId()
        {
            var userId = _currentUser.UserId;
            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");
            return userId.Value;
        }

        private async Task ExpireStaleOffersAsync(int sessionOccurrenceId)
        {
            var now = DateTime.UtcNow;

            var stale = await _context.WaitingListEntries
                .Where(e => e.SessionOccurrenceId == sessionOccurrenceId &&
                            e.Status == WaitingListStatus.Notified &&
                            e.OfferExpiresAt != null &&
                            e.OfferExpiresAt <= now)
                .ToListAsync();

            foreach (var entry in stale)
                await ExpireEntryAsync(entry);
        }

        private async Task ExpireEntryAsync(WaitingListEntry entry)
        {
            // Save the new status first: releasing the hold calls back into Process.
            entry.Status = WaitingListStatus.Expired;
            entry.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await ReleaseHoldAsync(entry);
        }

        // Cancels the held booking through IBookingService: the seats go back to the session.
        private async Task ReleaseHoldAsync(WaitingListEntry entry)
        {
            if (!entry.HeldBookingId.HasValue)
                return;

            await _bookingService.CancelBookingAsync(
                entry.HeldBookingId.Value,
                entry.CustomerId);
        }

        private async Task<int> GetPositionAsync(WaitingListEntry e)
        {
            if (e.Status != WaitingListStatus.Waiting &&
                e.Status != WaitingListStatus.Notified)
                return 0;

            return await _context.WaitingListEntries.CountAsync(x =>
                x.SessionOccurrenceId == e.SessionOccurrenceId &&
                (x.Status == WaitingListStatus.Waiting ||
                 x.Status == WaitingListStatus.Notified) &&
                (x.CreatedAt < e.CreatedAt ||
                 (x.CreatedAt == e.CreatedAt && x.Id <= e.Id)));
        }

        private async Task<List<WaitingListEntryDto>> MapAsync(
            List<WaitingListEntry> entries)
        {
            var venueIds = entries.Select(e => e.VenueId).Distinct().ToList();
            var occurrenceIds = entries
                .Select(e => e.SessionOccurrenceId).Distinct().ToList();

            var venueNames = await _context.Venues
                .AsNoTracking()
                .Where(v => venueIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, v => v.Name);

            var startTimes = await _context.SessionOccurrences
                .AsNoTracking()
                .Where(o => occurrenceIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.StartAt);

            var result = new List<WaitingListEntryDto>();

            foreach (var e in entries)
            {
                result.Add(new WaitingListEntryDto
                {
                    Id = e.Id,
                    VenueId = e.VenueId,
                    VenueName = venueNames.TryGetValue(e.VenueId, out var n)
                        ? n : string.Empty,
                    SessionOccurrenceId = e.SessionOccurrenceId,
                    SessionStartAt = startTimes.TryGetValue(
                        e.SessionOccurrenceId, out var s) ? s : null,
                    CustomerId = e.CustomerId,
                    PartySize = e.PartySize,
                    Position = await GetPositionAsync(e),
                    Status = e.Status.ToString(),
                    HeldBookingId = e.HeldBookingId,
                    NotifiedAt = e.NotifiedAt,
                    OfferExpiresAt = e.OfferExpiresAt,
                    CreatedAt = e.CreatedAt
                });
            }

            return result;
        }
    }
}
