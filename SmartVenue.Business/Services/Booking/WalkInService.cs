
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.DTOs.WalkIn;

using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Enums;

using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Occupancy;

namespace SmartVenue.Business.Services.Booking
{
    public class WalkInService : IWalkInService
    {
        private const int MaxConcurrencyAttempts = 3;
        private const int FallbackHoldMinutes = 15;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IQrTicketService _qrTicketService;
        private readonly IOccupancyNotifier _occupancyNotifier;

        public WalkInService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IQrTicketService qrTicketService,
            IOccupancyNotifier occupancyNotifier)
        {
            _context = context;
            _currentUser = currentUser;
            _qrTicketService = qrTicketService;
            _occupancyNotifier = occupancyNotifier;
        }

        public async Task<QrTicketDto> CreateWalkInAsync(
            CreateWalkInDto dto)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            if (dto == null || dto.Items == null ||
                dto.Items.Count == 0)
            {
                throw new InvalidOperationException(
                    "Booking items are required.");
            }

            if (string.IsNullOrWhiteSpace(dto.WalkInName))
                throw new InvalidOperationException(
                    "Guest name is required.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                throw new InvalidOperationException(
                    "Ticket quantity must be greater than zero.");

            if (dto.Items.GroupBy(i => i.SessionTicketTypeId)
                .Any(g => g.Count() > 1))
            {
                throw new InvalidOperationException(
                    "Duplicate ticket types are not allowed.");
            }

            if (dto.VenueId <= 0 ||
                dto.VenueOfferingId <= 0 ||
                dto.SessionOccurrenceId <= 0)
            {
                throw new InvalidOperationException(
                    "Invalid venue or session information.");
            }

            for (int attempt = 1;
                 attempt <= MaxConcurrencyAttempts;
                 attempt++)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    // Load venue and verify authorization
                    var venue = await _context.Venues
                        .FirstOrDefaultAsync(v => v.Id == dto.VenueId);

                    if (venue == null)
                        throw new InvalidOperationException(
                            "Venue not found.");

                    var isOwner = venue.OwnerId == userId.Value;

                    var isAuthorizedEmployee =
                        await _context.VenueEmployees.AnyAsync(e =>
                            e.UserId == userId.Value &&
                            e.VenueId == dto.VenueId &&
                            e.IsActive &&
                            e.CanRegisterWalkIn);

                    if (!isOwner && !isAuthorizedEmployee)
                        throw new UnauthorizedAccessException(
                            "You are not allowed to register Walk-In bookings for this venue.");

                    // Load session occurrence
                    var occurrence = await _context.SessionOccurrences
                        .Include(o => o.VenueSession)
                            .ThenInclude(s => s.VenueOffering)
                        .Include(o => o.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(o =>
                            o.Id == dto.SessionOccurrenceId);

                    if (occurrence == null)
                        throw new InvalidOperationException(
                            "Session occurrence not found.");

                    if (isWalkIn)
                    {
                        // Permission is checked inside the Service, not only in the UI.
                        if (!await _employees.HasPermissionAsync(
                                actingUserId!.Value, occurrence.VenueId, "CanRegisterWalkIn"))
                        {
                            throw new UnauthorizedAccessException(
                                "You are not allowed to register Walk-In bookings for this venue.");
                        }
                    }

                    var now = DateTime.UtcNow;

                    // Lazy expiry: expired holds must not keep seats (same transaction).
                    var freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context, occurrence.Id, actingUserId, now);

                    if (occurrence.Status != SessionOccurrenceStatus.Open)
                        throw new InvalidOperationException(
                            "Session is not open for booking.");

                    if (!occurrence.VenueSession.IsActive)
                        throw new InvalidOperationException("Session is inactive.");

                    if (isWalkIn && !occurrence.VenueSession.VenueOffering.IsActive)
                        throw new InvalidOperationException("Venue offering is inactive.");

                    if (occurrence.EndAt <= now)
                        throw new InvalidOperationException("Cannot book a session that has already ended.");

                    if (occurrence.VenueId != dto.VenueId ||
                        occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
                        throw new InvalidOperationException("Invalid venue or offering.");

                    var totalPeople = dto.Items.Sum(i => i.Quantity);
                    var policy = occurrence.Venue?.Policy;

                    if (policy != null && totalPeople > policy.MaxPartySize)
                    {
                        throw new InvalidOperationException(
                            "Session is inactive.");

                    if (!occurrence.VenueSession.VenueOffering.IsActive)
                        throw new InvalidOperationException(
                            "Venue offering is inactive.");

                    if (occurrence.EndAt <= DateTime.UtcNow)
                        throw new InvalidOperationException(
                            "Cannot register a session that has already ended.");

                    if (occurrence.VenueId != dto.VenueId ||
                        occurrence.VenueSession.VenueOfferingId !=
                            dto.VenueOfferingId)
                    {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                throw new InvalidOperationException("Booking items are required.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                throw new InvalidOperationException("Ticket quantity must be greater than zero.");

            if (dto.Items.GroupBy(i => i.SessionTicketTypeId).Any(g => g.Count() > 1))
                throw new InvalidOperationException("Duplicate ticket types are not allowed.");

            for (int attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    var booking = await _context.Bookings
                        .Include(b => b.Items)
                        .Include(b => b.SessionOccurrence)
                            .ThenInclude(o => o.VenueSession)
                        .Include(b => b.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(b =>
                            b.Id == bookingId &&
                            b.CustomerId == customerId);

                    if (booking == null)
                        return null;

                    var now = DateTime.UtcNow;

                    // Lazy expiry first: an expired hold can no longer be edited.
                    var freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context, booking.SessionOccurrenceId, customerId, now);

                    if (freedByExpiry > 0)
                    {
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        await TriggerWaitingListAsync(booking.SessionOccurrenceId);
                    }

                    if (booking.Status != BookingStatus.Pending ||
                        booking.HoldExpiresAt == null ||
                        booking.HoldExpiresAt <= now)
                    {
                        return null;
                    }

                    if (freedByExpiry > 0)
                    {
                        // The transaction above was already committed; start from a clean state.
                        _context.ChangeTracker.Clear();
                        continue;
                    }

                    var occurrence = booking.SessionOccurrence;

                    if (occurrence.Status != SessionOccurrenceStatus.Open ||
                        !occurrence.VenueSession.IsActive ||
                        occurrence.EndAt <= now)
                    {
                        throw new InvalidOperationException(
                            "Invalid venue or offering.");
                    }

                    // Validate total party size
                    var totalPeople = dto.Items.Sum(i => i.Quantity);

                    if (occurrence.Venue?.Policy != null &&
                        totalPeople > occurrence.Venue.Policy.MaxPartySize)
                    {
                        throw new InvalidOperationException(
                            $"Party size cannot exceed the venue maximum of {occurrence.Venue.Policy.MaxPartySize} guests.");
                    }

                    // Validate available capacity
                    if (totalPeople >
                        occurrence.Capacity - occurrence.ReservedCount)
                    {
                        throw new InvalidOperationException(
                            "Not enough available capacity.");
                    }

                    // Load active ticket types
                    var ticketIds = dto.Items
                        .Select(i => i.SessionTicketTypeId)
                        .ToList();

                    var ticketTypes = await _context.SessionTicketTypes
                        .Where(t =>
                            ticketIds.Contains(t.Id) &&
                            t.VenueSessionId == occurrence.VenueSessionId &&
                            t.IsActive)
                        .ToListAsync();

                    if (ticketTypes.Count != ticketIds.Count)
                    {
                        throw new InvalidOperationException(
                            "Invalid or inactive ticket type.");
                    }

                    var ticketLookup = ticketTypes
                        .ToDictionary(t => t.Id);

                    var newTotalAmount = 0m;

                    // Remove the old booking items.
                    _context.BookingItems.RemoveRange(booking.Items);
                    booking.Items.Clear();

                    // Add the updated booking items.
                    foreach (var item in dto.Items)
                    {
                        var ticket = ticketLookup[item.SessionTicketTypeId];
                        var lineTotal = ticket.Price * item.Quantity;

                        booking.Items.Add(new BookingItem
                        {
                            BookingId = booking.Id,
                            SessionTicketTypeId = ticket.Id,
                            Quantity = item.Quantity,
                            UnitPrice = ticket.Price,
                            LineTotal = lineTotal,
                            CreatedAt = now,
                            CreatedBy = _currentUser.UserId
                        });

                        newTotalAmount += lineTotal;
                    }

                    // Update reserved capacity using the difference.
                    occurrence.ReservedCount =
                        occurrence.ReservedCount -
                        booking.TotalPeople +
                        newTotalPeople;

                    booking.TotalPeople = newTotalPeople;
                    booking.TotalAmount = newTotalAmount;
                    booking.UpdatedAt = now;
                    booking.UpdatedBy = _currentUser.UserId;

                    // Record the update in booking history.
                    await _context.BookingStatusHistories.AddAsync(
                        new BookingStatusHistory
                        {
                            BookingId = booking.Id,
                            FromStatus = BookingStatus.Pending,
                            ToStatus = BookingStatus.Pending,
                            ChangedByUserId = customerId,
                            Reason = "Pending booking updated by customer",
                            ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = _currentUser.UserId
                        });

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return await GetBookingByIdAsync(booking.Id);
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();

                    if (attempt == MaxConcurrencyAttempts)
                    {
                        throw new InvalidOperationException(
                            "Booking update failed because session capacity was changed by another request. Please try again.");
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            throw new InvalidOperationException(
                "Booking update failed because session capacity was changed by another request. Please try again.");
        }

        // =====================================================
        // CANCEL (Confirmed booking, or a Pending hold)
        // =====================================================

        public async Task<bool> CancelBookingAsync(int bookingId, int customerId)
        {
            int? occurrenceToProcess = null;
            string? notifyMessage = null;
            int? refundIdToProcess = null;
            var result = false;

            await using (var transaction =
                await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    var booking = await _context.Bookings
                        .Include(b => b.SessionOccurrence)
                        .Include(b => b.QrTicket)
                        .Include(b => b.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(b =>
                            b.Id == bookingId &&
                            b.CustomerId == customerId);

                    if (booking == null)
                        return false;

                    var now = DateTime.UtcNow;
                    var occurrence = booking.SessionOccurrence;

                    // Create Walk-In booking
                    var booking = new SmartVenue.Business.Entities.BookingEntities.Booking
                    {
                        BookingCode =
                            $"BK-{Guid.NewGuid():N}".ToUpperInvariant(),

                        CustomerId = null,

                        VenueId = occurrence.VenueId,
                        VenueOfferingId = dto.VenueOfferingId,
                        SessionOccurrenceId = occurrence.Id,

                        WalkInName = dto.WalkInName.Trim(),
                        WalkInPhone = string.IsNullOrWhiteSpace(dto.WalkInPhone)
                            ? null
                            : dto.WalkInPhone.Trim(),

                        Source = BookingSource.WalkIn,

                        TotalPeople = totalPeople,
                        TotalAmount = 0,

                        Status = BookingStatus.Confirmed,

                            await _context.BookingStatusHistories.AddAsync(
                                new BookingStatusHistory
                                {
                                    BookingId = booking.Id,
                                    FromStatus = oldStatus,
                                    ToStatus = BookingStatus.Cancelled,
                                    ChangedByUserId = customerId,
                                    Reason = wasConfirmed ? "Cancelled by customer" : "Hold released by customer",
                                    ChangedAt = now,
                        CreatedAt = now,
                        CreatedBy = userId
                    };

                    // Create booking items
                    foreach (var item in dto.Items)
                    {
                        var ticket = ticketLookup[
                            item.SessionTicketTypeId];

                        var lineTotal =
                            ticket.Price * item.Quantity;

                        booking.Items.Add(new BookingItem
                        {
                            SessionTicketTypeId = ticket.Id,
                            Quantity = item.Quantity,
                            UnitPrice = ticket.Price,
                            LineTotal = lineTotal,

                    await _context.BookingStatusHistories.AddAsync(
                        new BookingStatusHistory
                        {
                            BookingId = booking.Id,
                            FromStatus = BookingStatus.Confirmed,
                            ToStatus = BookingStatus.NoShow,
                            ChangedByUserId = null,
                            Reason = "Session ended without a recorded visit.",
                            ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = userId
                        });

                        booking.TotalAmount += lineTotal;
                    }

                    // Reserve session capacity
                    occurrence.ReservedCount += totalPeople;

                    // Record booking status history
                    booking.StatusHistory.Add(
                        new BookingStatusHistory
                        {
                            FromStatus = null,
                            ToStatus = BookingStatus.Confirmed,

                            ChangedByUserId = userId.Value,

                            Reason = "Walk-In booking created",
                            ChangedAt = now,
                CreatedAt = now,
                CreatedBy = actorId
            });

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                return false;
            }

            return true;
        }

        /// <summary>
        /// Completes a Hold that needs no payment (e.g. a waiting-list offer for a free session).
        /// Held bookings that must be paid go through IPaymentService instead.
        /// </summary>
        private async Task<bool> ConfirmFreeHoldAsync(
            BookingEntity booking,
            int actorId,
            string? reason)
        {
            if (booking.CustomerId != actorId)
                throw new UnauthorizedAccessException(
                    "Only the booking owner can confirm this booking.");

            if (booking.Status != BookingStatus.Pending)
                return false;

            if (booking.Venue?.Policy?.RequiresPayment == true && booking.TotalAmount > 0)
                throw new InvalidOperationException(
                    "This booking must be paid before it is confirmed.");

            var now = DateTime.UtcNow;

            if (!booking.HoldExpiresAt.HasValue || booking.HoldExpiresAt.Value <= now)
            {
                var occurrenceId = booking.SessionOccurrenceId;
                _context.ChangeTracker.Clear();
                await ExpireStaleHoldsAsync(occurrenceId);
                return false;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                booking.Status = BookingStatus.Confirmed;
                booking.UpdatedAt = now;
                booking.UpdatedBy = actorId;

                await _context.BookingStatusHistories.AddAsync(new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = BookingStatus.Pending,
                    ToStatus = BookingStatus.Confirmed,
                    ChangedByUserId = actorId,
                    Reason = reason ?? "Hold confirmed",
                    ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = userId
                        });

                    await _context.Bookings.AddAsync(booking);

                    await _context.SaveChangesAsync();

                    // Generate QR ticket
                    var qrTicket =
                        await _qrTicketService.GenerateQrTicketAsync(
                            new GenerateQrTicketDto
                            {
                                BookingId = booking.Id
                            });

                    await transaction.CommitAsync();

                    // Notify connected staff after successful commit.
                    await _occupancyNotifier.PublishAsync(dto.VenueId);

                    return qrTicket;
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();

                    _context.ChangeTracker.Clear();

                    if (attempt == MaxConcurrencyAttempts)
                    {
                        throw new InvalidOperationException(
                            "Walk-In registration failed because session capacity was changed by another request. Please try again.");
                    }
            catch (DbUpdateConcurrencyException)
            {
                // Someone else expired the same hold first; their result is what we want.
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                return false;
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }

            await TriggerWaitingListAsync(sessionOccurrenceId);
            return true;
        }

        /// <summary>Expires holds of every occurrence that has a stale Pending booking in the given set.</summary>
        private async Task ExpireStaleHoldsWhereAsync(IQueryable<BookingEntity> scope)
        {
            var now = DateTime.UtcNow;

            var occurrenceIds = await scope
                .AsNoTracking()
                .Where(b =>
                    b.Status == BookingStatus.Pending &&
                    b.HoldExpiresAt != null &&
                    b.HoldExpiresAt <= now)
                .Select(b => b.SessionOccurrenceId)
                .Distinct()
                .ToListAsync();

            foreach (var occurrenceId in occurrenceIds)
                await ExpireStaleHoldsAsync(occurrenceId);
            }

            throw new InvalidOperationException(
                "Walk-In registration failed. Please try again.");
        }
    }
}
