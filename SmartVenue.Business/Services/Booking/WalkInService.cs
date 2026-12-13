
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.DTOs.WalkIn;

using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Enums;

using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Occupancy;

namespace SmartVenue.Business.Services.Booking
{
    public class WalkInService : IWalkInService
    {
        private const int MaxConcurrencyAttempts = 3;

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

                    if (occurrence.Status != SessionOccurrenceStatus.Open)
                        throw new InvalidOperationException(
                            "Session is not open for booking.");

                    if (!occurrence.VenueSession.IsActive)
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
                        throw new InvalidOperationException(
                            "Invalid or inactive ticket type.");

                    var ticketLookup = ticketTypes
                        .ToDictionary(t => t.Id);

                    var now = DateTime.UtcNow;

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
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            throw new InvalidOperationException(
                "Walk-In registration failed. Please try again.");
        }
    }
}
