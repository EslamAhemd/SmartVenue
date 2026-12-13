using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.WaitingList;
using BookingEntity = SmartVenue.Business.Entities.BookingEntities.Booking;

namespace SmartVenue.Business.Services.Booking
{
    public class BookingService : IBookingService
    {
        private const int MaxConcurrencyAttempts = 3;
        private const int FallbackHoldMinutes = 15;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IQrTicketService _qrTicketService;
        private readonly INotificationService _notificationService;
        private readonly IVenueEmployeeService _employees;
        private readonly IPlatformSettingsReader _settings;
        private readonly ILogger<BookingService>? _logger;

        // Booking <-> WaitingList call each other (V2 contracts), so this side is resolved lazily.
        private readonly Lazy<IWaitingListService> _waitingList;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly Lazy<IPaymentService> _paymentService;

        public BookingService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IQrTicketService qrTicketService,
            INotificationService notificationService,
            IVenueEmployeeService employees,
            IPlatformSettingsReader settings,
            Lazy<IWaitingListService> waitingList,
            IVenueCatalogService venueCatalog,
            Lazy<IPaymentService> paymentService,
            ILogger<BookingService>? logger = null)
        {
            _context = context;
            _currentUser = currentUser;
            _qrTicketService = qrTicketService;
            _notificationService = notificationService;
            _employees = employees;
            _settings = settings;
            _waitingList = waitingList;
            _venueCatalog = venueCatalog;
            _paymentService = paymentService;
            _logger = logger;
        }

        // =====================================================
        // CREATE
        // =====================================================

        public async Task<BookingDto> CreateBookingAsync(
            int customerId,
            CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                throw new InvalidOperationException("Booking items are required.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                throw new InvalidOperationException("Ticket quantity must be greater than zero.");

            if (dto.Items.GroupBy(i => i.SessionTicketTypeId).Any(g => g.Count() > 1))
                throw new InvalidOperationException("Duplicate ticket types are not allowed.");

            var isWalkIn = dto.Source == BookingSource.WalkIn;
            var actingUserId = _currentUser.UserId;

            if (isWalkIn)
            {
                if (!actingUserId.HasValue)
                    throw new UnauthorizedAccessException("You must be logged in.");

                if (string.IsNullOrWhiteSpace(dto.WalkInName))
                    throw new InvalidOperationException("Guest name is required.");
            }

            for (int attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    if (!isWalkIn)
                    {
                        var customerExists = await _context.ApplicationUsers
                            .AnyAsync(u => u.Id == customerId);

                        if (!customerExists)
                            throw new InvalidOperationException("Customer not found.");
                    }

                    var occurrence = await _context.SessionOccurrences
                        .Include(o => o.VenueSession)
                            .ThenInclude(s => s.VenueOffering)
                        .Include(o => o.Venue)
                            .ThenInclude(v => v.Policy)
                        .FirstOrDefaultAsync(o => o.Id == dto.SessionOccurrenceId);

                    if (occurrence == null)
                        throw new InvalidOperationException("Session occurrence not found.");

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
                        throw new InvalidOperationException("Session is not open for booking.");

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
                            $"Party size cannot exceed the venue maximum of {policy.MaxPartySize} guests.");
                    }

                    if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
                        throw new InvalidOperationException("Not enough available capacity.");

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
                        throw new InvalidOperationException("Invalid or inactive ticket type.");

                    var ticketLookup = ticketTypes.ToDictionary(t => t.Id);

                    var items = new List<BookingItem>();
                    decimal totalAmount = 0;

                    foreach (var item in dto.Items)
                    {
                        var ticket = ticketLookup[item.SessionTicketTypeId];
                        var lineTotal = ticket.Price * item.Quantity;

                        items.Add(new BookingItem
                        {
                            SessionTicketTypeId = ticket.Id,
                            Quantity = item.Quantity,
                            UnitPrice = ticket.Price,
                            LineTotal = lineTotal,
                            CreatedAt = now,
                            CreatedBy = actingUserId
                        });

                        totalAmount += lineTotal;
                    }

                    // Pending Hold when somebody still has to pay (or when the waiting list offers a seat).
                    // Free bookings are confirmed immediately, exactly like V1.
                    bool needsHold;
                    int holdMinutes;

                    if (dto.HoldMinutesOverride.HasValue)
                    {
                        needsHold = true;
                        holdMinutes = Math.Max(1, dto.HoldMinutesOverride.Value);
                    }
                    else
                    {
                        needsHold = totalAmount > 0 &&
                                    (isWalkIn || policy?.RequiresPayment == true);
                        holdMinutes = policy is { HoldMinutes: > 0 }
                            ? policy.HoldMinutes
                            : await _settings.GetIntAsync(
                                PlatformSettingKeys.DefaultHoldMinutes,
                                FallbackHoldMinutes);
                    }

                    var historyActor = isWalkIn ? actingUserId : (actingUserId ?? customerId);

                    var booking = new BookingEntity
                    {
                        BookingCode = $"BK-{Guid.NewGuid():N}".ToUpperInvariant(),
                        CustomerId = isWalkIn ? null : customerId,
                        VenueId = occurrence.VenueId,
                        VenueOfferingId = dto.VenueOfferingId,
                        SessionOccurrenceId = occurrence.Id,
                        TotalPeople = totalPeople,
                        TotalAmount = totalAmount,
                        Source = isWalkIn ? BookingSource.WalkIn : BookingSource.Online,
                        WalkInName = isWalkIn ? dto.WalkInName!.Trim() : null,
                        WalkInPhone = isWalkIn && !string.IsNullOrWhiteSpace(dto.WalkInPhone)
                            ? dto.WalkInPhone.Trim()
                            : null,
                        Status = needsHold ? BookingStatus.Pending : BookingStatus.Confirmed,
                        HoldExpiresAt = needsHold ? now.AddMinutes(holdMinutes) : null,
                        CreatedAt = now,
                        CreatedBy = actingUserId
                    };

                    foreach (var item in items)
                        booking.Items.Add(item);

                    occurrence.ReservedCount += totalPeople;

                    booking.StatusHistory.Add(new BookingStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = booking.Status,
                        ChangedByUserId = historyActor,
                        Reason = isWalkIn
                            ? "Walk-In booking created"
                            : needsHold ? "Booking created - awaiting payment" : "Booking created",
                        ChangedAt = now,
                        CreatedAt = now,
                        CreatedBy = actingUserId
                    });

                    await _context.Bookings.AddAsync(booking);
                    await _context.SaveChangesAsync();

                    // Online + confirmed: the QR is generated INSIDE the same transaction,
                    // so a confirmed booking can never exist without its ticket.
                    QrTicketDto? generatedTicket = null;

                    if (!needsHold && !isWalkIn)
                    {
                        generatedTicket = await _qrTicketService.GenerateQrTicketAsync(
                            new GenerateQrTicketDto { BookingId = booking.Id });
                    }

                    await transaction.CommitAsync();

                    // ---- after commit: side effects only ----
                    if (freedByExpiry > 0)
                        await TriggerWaitingListAsync(occurrence.Id);

                    var result = await GetBookingByIdAsync(booking.Id)
                        ?? throw new InvalidOperationException(
                            "Could not retrieve the created booking.");

                    if (generatedTicket != null)
                    {
                        await _notificationService.SendNotificationAsync(
                            new SendNotificationDto
                            {
                                UserId = customerId,
                                Type = NotificationType.BookingConfirmed,
                                Title = "Booking Confirmed",
                                Message = $"Your booking {booking.BookingCode} at {occurrence.Venue?.Name ?? "the venue"} for {totalPeople} guest(s) is confirmed.",
                                RelatedEntityType = "Booking",
                                RelatedEntityId = booking.Id
                            });

                        result.QrTicketId = generatedTicket.Id;
                        result.QrTicketStatus = generatedTicket.Status;
                        result.QrToken = generatedTicket.Token;
                    }

                    return result;
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();

                    if (attempt == MaxConcurrencyAttempts)
                    {
                        throw new InvalidOperationException(
                            "Booking failed because the session capacity was changed by another request. Please try again.");
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            throw new InvalidOperationException(
                "Booking failed because the session capacity was changed by another request. Please try again.");
        }

        // =====================================================
        // UPDATE (Pending hold only)
        // =====================================================

        public async Task<BookingDto?> UpdateBookingAsync(
            int bookingId,
            int customerId,
            UpdateBookingDto dto)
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
                            "This session is no longer available for booking.");
                    }

                    var newTotalPeople = dto.Items.Sum(i => i.Quantity);

                    if (booking.Venue?.Policy != null &&
                        newTotalPeople > booking.Venue.Policy.MaxPartySize)
                    {
                        throw new InvalidOperationException(
                            $"Party size cannot exceed the venue maximum of {booking.Venue.Policy.MaxPartySize} guests.");
                    }

                    // The current booking already occupies its old capacity.
                    var availableCapacity =
                        occurrence.Capacity -
                        occurrence.ReservedCount +
                        booking.TotalPeople;

                    if (newTotalPeople > availableCapacity)
                    {
                        throw new InvalidOperationException(
                            "Not enough available capacity.");
                    }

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

                    var ticketLookup = ticketTypes.ToDictionary(t => t.Id);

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

                    // Lazy expiry first (this booking may itself be an expired hold).
                    var freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context, occurrence.Id, customerId, now);

                    if (booking.Status != BookingStatus.Confirmed &&
                        booking.Status != BookingStatus.Pending)
                    {
                        if (freedByExpiry > 0)
                        {
                            await _context.SaveChangesAsync();
                            await transaction.CommitAsync();
                            occurrenceToProcess = occurrence.Id;
                        }
                        else
                        {
                            return false;
                        }
                    }
                    else
                    {
                        var wasConfirmed = booking.Status == BookingStatus.Confirmed;

                        // Enforce VenuePolicy cancellation cutoff (confirmed bookings only;
                        // releasing an unpaid hold is always allowed).
                        var cutoffMinutes = booking.Venue?.Policy?.CancellationCutoffMinutes ?? 0;
                        if (wasConfirmed &&
                            cutoffMinutes > 0 &&
                            now > occurrence.StartAt.AddMinutes(-cutoffMinutes))
                        {
                            if (freedByExpiry > 0)
                            {
                                await _context.SaveChangesAsync();
                                await transaction.CommitAsync();
                                occurrenceToProcess = occurrence.Id;
                            }
                            else
                            {
                                return false;
                            }
                        }
                        else
                        {
                            if (occurrence.ReservedCount < booking.TotalPeople)
                                throw new InvalidOperationException(
                                    "Reserved count is inconsistent with the booking.");

                            var oldStatus = booking.Status;

                            // Return reserved capacity
                            occurrence.ReservedCount -= booking.TotalPeople;

                            booking.Status = BookingStatus.Cancelled;
                            booking.CancelledAt = now;
                            booking.UpdatedAt = now;
                            booking.UpdatedBy = _currentUser.UserId;

                            // An unpaid payment of a cancelled hold must not stay Pending.
                            var pendingPayments = await _context.PaymentTransactions
                                .Where(p =>
                                    p.BookingId == booking.Id &&
                                    p.Status == PaymentStatus.Pending)
                                .ToListAsync();

                            foreach (var payment in pendingPayments)
                            {
                                payment.Status = PaymentStatus.Cancelled;
                                payment.UpdatedAt = now;
                                payment.UpdatedBy = _currentUser.UserId;
                            }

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
                                    CreatedBy = _currentUser.UserId
                                });

                            if (wasConfirmed)
                            {
                                var policy = await _venueCatalog.GetVenuePolicyAsync(booking.VenueId);
                                var paidPayment = await _context.PaymentTransactions
                                    .Where(p => p.BookingId == booking.Id &&
                                                (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded))
                                    .OrderByDescending(p => p.PaidAt)
                                    .FirstOrDefaultAsync();
                                if (policy != null && paidPayment?.Method == PaymentMethod.Online)
                                {
                                    var minutesBeforeStart = (occurrence.StartAt - now).TotalMinutes;
                                    var fullCutoff = policy.FullRefundCutoffMinutes ?? policy.CancellationCutoffMinutes;
                                    var refundPercent = policy.RefundPolicyType switch
                                    {
                                        SmartVenue.Business.Enums.RefundPolicyType.Full => minutesBeforeStart >= fullCutoff ? 100m : 0m,
                                        SmartVenue.Business.Enums.RefundPolicyType.Tiered when minutesBeforeStart >= fullCutoff => 100m,
                                        SmartVenue.Business.Enums.RefundPolicyType.Tiered => Math.Clamp(policy.PartialRefundPercent ?? 0m, 0m, 100m),
                                        _ => 0m
                                    };
                                    var refundAmount = decimal.Round(paidPayment.Amount * refundPercent / 100m, 2);
                                    if (refundAmount > 0)
                                    {
                                        var refund = await _paymentService.Value.RefundPaymentAsync(
                                            paidPayment.Id,
                                            refundAmount,
                                            "Booking cancelled by customer.",
                                            System.Text.Json.JsonSerializer.Serialize(new
                                            {
                                                policy.RefundPolicyType,
                                                policy.FullRefundCutoffMinutes,
                                                policy.PartialRefundPercent,
                                                refundPercent,
                                                CalculatedAtUtc = now
                                            }));
                                        refundIdToProcess = refund.Id;
                                    }
                                }
                            }

                            await _context.SaveChangesAsync();

                            // Revoke QR ticket via IQrTicketService (same transaction)
                            if (booking.QrTicket != null &&
                                booking.QrTicket.Status == TicketStatus.Active)
                            {
                                await _qrTicketService.RevokeQrTicketAsync(booking.QrTicket.Id);
                            }

                            await transaction.CommitAsync();

                            result = true;
                            occurrenceToProcess = occurrence.Id;

                            if (wasConfirmed)
                                notifyMessage = $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} has been cancelled.";
                        }
                    }
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync();
                    return false;
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            // ---- after commit ----
            if (refundIdToProcess.HasValue)
            {
                try
                {
                    await _paymentService.Value.RetryRefundAsync(refundIdToProcess.Value);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Refund request failed after booking {BookingId} was cancelled.", bookingId);
                }
            }

            if (notifyMessage != null)
            {
                await _notificationService.SendNotificationAsync(new SendNotificationDto
                {
                    UserId = customerId,
                    Type = NotificationType.BookingCancelled,
                    Title = "Booking Cancelled",
                    Message = notifyMessage,
                    RelatedEntityType = "Booking",
                    RelatedEntityId = bookingId
                });
            }

            // Freed seats may be offered to the next person on the waiting list.
            if (occurrenceToProcess.HasValue)
                await TriggerWaitingListAsync(occurrenceToProcess.Value);

            return result;
        }

        // =====================================================
        // QUERIES
        // =====================================================

        private static readonly Expression<Func<BookingEntity, BookingDto>> ToDto = b => new BookingDto
        {
            BookingId = b.Id,
            CustomerId = b.CustomerId,
            BookingCode = b.BookingCode,

            VenueId = b.VenueId,
            VenueName = b.Venue.Name,

            VenueOfferingId = b.VenueOfferingId,
            SessionOccurrenceId = b.SessionOccurrenceId,

            TotalPeople = b.TotalPeople,
            TotalAmount = b.TotalAmount,

            Status = b.Status.ToString(),
            Source = b.Source.ToString(),

            BookingDate = b.CreatedAt,
            HoldExpiresAt = b.HoldExpiresAt,

            WalkInName = b.WalkInName,
            WalkInPhone = b.WalkInPhone,

            QrTicketId = b.QrTicket != null ? b.QrTicket.Id : (int?)null,
            QrTicketStatus = b.QrTicket != null ? b.QrTicket.Status.ToString() : null,

            Items = b.Items.Select(i => new BookingItemDto
            {
                SessionTicketTypeId = i.SessionTicketTypeId,
                TicketTypeName = i.SessionTicketType.Name,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.LineTotal
            }).ToList()
        };

        public async Task<BookingDto?> GetBookingByIdAsync(int bookingId)
        {
            // Page open: an expired hold is expired here, not shown as still active.
            await ExpireStaleHoldsWhereAsync(
                _context.Bookings.Where(b => b.Id == bookingId));

            return await _context.Bookings
                .AsNoTracking()
                .Where(b => b.Id == bookingId)
                .Select(ToDto)
                .FirstOrDefaultAsync();
        }

        public async Task<List<BookingDto>> GetCustomerBookingsAsync(int customerId)
        {
            await ExpireStaleHoldsWhereAsync(
                _context.Bookings.Where(b => b.CustomerId == customerId));

            return await _context.Bookings
                .AsNoTracking()
                .Where(b => b.CustomerId == customerId)
                .OrderByDescending(b => b.CreatedAt)
                .Select(ToDto)
                .ToListAsync();
        }

        public async Task<BookingStatsDto> GetBookingStatsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null)
        {
            await EnsureVenueOwnerAsync(venueId, "view booking statistics");

            var query = _context.Bookings
                .AsNoTracking()
                .Where(b => b.VenueId == venueId);

            if (from.HasValue)
                query = query.Where(b => b.CreatedAt >= from.Value);

            if (to.HasValue)
                query = query.Where(b => b.CreatedAt <= to.Value);

            var statusCounts = await query
                .GroupBy(b => b.Status)
                .Select(g => new
                {
                    Status = g.Key,
                    Count = g.Count()
                })
                .ToListAsync();

            var now = DateTime.UtcNow;

            // V2 decision: No-show is computed by query (Confirmed, session already ended, no Visit).
            // It is only persisted by a Background Job in V3.
            var noShowCount = await query
                .Where(b =>
                    b.Status == BookingStatus.Confirmed &&
                    b.SessionOccurrence.EndAt < now &&
                    !b.Visits.Any())
                .CountAsync();

            var walkInCount = await query
                .Where(b => b.Source == BookingSource.WalkIn)
                .CountAsync();

            var stats = new BookingStatsDto
            {
                NoShowBookings = noShowCount,
                WalkInBookings = walkInCount
            };

            foreach (var item in statusCounts)
            {
                stats.TotalBookings += item.Count;

                switch (item.Status)
                {
                    case BookingStatus.Pending:
                        stats.PendingBookings = item.Count;
                        break;

                    case BookingStatus.Confirmed:
                        stats.ConfirmedBookings = item.Count;
                        break;

                    case BookingStatus.Cancelled:
                        stats.CancelledBookings = item.Count;
                        break;

                    case BookingStatus.Completed:
                        stats.CompletedBookings = item.Count;
                        break;

                    case BookingStatus.Expired:
                        stats.ExpiredBookings = item.Count;
                        break;

                    case BookingStatus.NoShow:
                        stats.NoShowBookings = item.Count;
                        break;
                }
            }

            // A computed no-show is still stored as Confirmed; do not count it twice.
            // Persisted NoShows are counted above; add only Confirmed bookings that
            // the maintenance job has not persisted yet.
            stats.NoShowBookings += noShowCount;
            stats.ConfirmedBookings = Math.Max(0, stats.ConfirmedBookings - noShowCount);

            return stats;
        }

        public async Task<List<BookingDto>> GetVenueBookingsAsync(int venueId)
        {
            await EnsureVenueOwnerAsync(venueId, "view bookings");

            await ExpireStaleHoldsWhereAsync(
                _context.Bookings.Where(b => b.VenueId == venueId));

            return await _context.Bookings
                .AsNoTracking()
                .Where(b => b.VenueId == venueId)
                .OrderByDescending(b => b.CreatedAt)
                .Select(ToDto)
                .ToListAsync();
        }

        public async Task<int> GetAvailableCapacityAsync(int sessionOccurrenceId)
        {
            await ExpireStaleHoldsAsync(sessionOccurrenceId);

            var occurrence = await _context.SessionOccurrences
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == sessionOccurrenceId);

            if (occurrence == null)
                throw new InvalidOperationException(
                    $"SessionOccurrence with ID {sessionOccurrenceId} not found.");

            return Math.Max(0, occurrence.Capacity - occurrence.ReservedCount);
        }

        public async Task<bool> ValidateBookingAsync(CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                return false;

            if (dto.Items.Any(i => i.Quantity <= 0))
                return false;

            if (dto.Items
                .GroupBy(i => i.SessionTicketTypeId)
                .Any(g => g.Count() > 1))
                return false;

            await ExpireStaleHoldsAsync(dto.SessionOccurrenceId);

            var occurrence = await _context.SessionOccurrences
                .AsNoTracking()
                .Include(o => o.VenueSession)
                .Include(o => o.Venue)
                    .ThenInclude(v => v.Policy)
                .FirstOrDefaultAsync(o => o.Id == dto.SessionOccurrenceId);

            if (occurrence == null)
                return false;

            if (occurrence.Status != SessionOccurrenceStatus.Open)
                return false;

            if (!occurrence.VenueSession.IsActive)
                return false;

            if (occurrence.EndAt <= DateTime.UtcNow)
                return false;

            if (occurrence.VenueId != dto.VenueId ||
                occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
                return false;

            var totalPeople = dto.Items.Sum(i => i.Quantity);

            if (occurrence.Venue?.Policy != null &&
                totalPeople > occurrence.Venue.Policy.MaxPartySize)
                return false;

            if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
                return false;

            var ticketTypeIds = dto.Items
                .Select(i => i.SessionTicketTypeId)
                .ToList();

            var validTicketTypes = await _context.SessionTicketTypes
                .Where(t =>
                    ticketTypeIds.Contains(t.Id) &&
                    t.VenueSessionId == occurrence.VenueSessionId &&
                    t.IsActive)
                .CountAsync();

            return validTicketTypes == ticketTypeIds.Count;
        }

        // =====================================================
        // V3 MAINTENANCE
        // =====================================================

        public async Task<int> MarkNoShowsAsync()
        {
            const int batchSize = 100;
            var now = DateTime.UtcNow;

            var bookingIds = await _context.Bookings
                .AsNoTracking()
                .Where(b =>
                    b.Status == BookingStatus.Confirmed &&
                    b.SessionOccurrence.EndAt < now &&
                    !b.Visits.Any())
                .OrderBy(b => b.SessionOccurrence.EndAt)
                .Select(b => b.Id)
                .Take(batchSize)
                .ToListAsync();

            var markedCount = 0;

            foreach (var bookingId in bookingIds)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    var booking = await _context.Bookings
                        .FirstOrDefaultAsync(b =>
                            b.Id == bookingId &&
                            b.Status == BookingStatus.Confirmed &&
                            b.SessionOccurrence.EndAt < now &&
                            !b.Visits.Any());

                    if (booking == null)
                    {
                        await transaction.RollbackAsync();
                        continue;
                    }

                    booking.Status = BookingStatus.NoShow;
                    booking.UpdatedAt = now;
                    booking.UpdatedBy = null;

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
                            CreatedBy = null
                        });

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    markedCount++;
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    _logger?.LogDebug(
                        ex,
                        "Booking {BookingId} changed while the no-show job was processing it.",
                        bookingId);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    _logger?.LogError(
                        ex,
                        "Failed to mark booking {BookingId} as a no-show; continuing the batch.",
                        bookingId);
                }
            }

            return markedCount;
        }

        public async Task<int> ExpireStaleBookingsAsync()
        {
            const int batchSize = 100;
            var now = DateTime.UtcNow;

            var occurrenceIds = await _context.Bookings
                .AsNoTracking()
                .Where(b =>
                    b.Status == BookingStatus.Pending &&
                    b.HoldExpiresAt.HasValue &&
                    b.HoldExpiresAt.Value <= now)
                .OrderBy(b => b.HoldExpiresAt)
                .Select(b => b.SessionOccurrenceId)
                .Distinct()
                .Take(batchSize)
                .ToListAsync();

            var expiredCount = 0;

            foreach (var occurrenceId in occurrenceIds)
            {
                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    var staleCount = await _context.Bookings.CountAsync(b =>
                        b.SessionOccurrenceId == occurrenceId &&
                        b.Status == BookingStatus.Pending &&
                        b.HoldExpiresAt.HasValue &&
                        b.HoldExpiresAt.Value <= now);

                    if (staleCount == 0)
                    {
                        await transaction.RollbackAsync();
                        continue;
                    }

                    var freedSeats = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                        _context,
                        occurrenceId,
                        actorUserId: null,
                        now);

                    if (freedSeats == 0)
                    {
                        await transaction.RollbackAsync();
                        continue;
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                    expiredCount += staleCount;

                    await TriggerWaitingListAsync(occurrenceId);
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    _logger?.LogDebug(
                        ex,
                        "Session occurrence {SessionOccurrenceId} changed while stale bookings were expiring.",
                        occurrenceId);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    _logger?.LogError(
                        ex,
                        "Failed to expire stale bookings for session occurrence {SessionOccurrenceId}; continuing the batch.",
                        occurrenceId);
                }
            }

            return expiredCount;
        }
        // =====================================================
        // STATUS CHANGES
        // =====================================================

        public async Task<bool> ChangeBookingStatusAsync(
            int bookingId,
            BookingStatus newStatus,
            int? changedByUserId,
            string? reason)
        {
            var actorId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("You must be logged in.");

            if (!Enum.IsDefined(typeof(BookingStatus), newStatus))
                return false;

            // V2: NoShow is computed by query (see GetBookingStatsAsync), it is not stored before V3.
            if (newStatus != BookingStatus.Confirmed &&
                newStatus != BookingStatus.Completed)
                return false;

            var booking = await _context.Bookings
                .Include(b => b.Venue)
                    .ThenInclude(v => v.Policy)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null)
                return false;

            if (newStatus == BookingStatus.Confirmed)
                return await ConfirmFreeHoldAsync(booking, actorId, reason);

            // Confirmed -> Completed: venue staff only.
            if (booking.Status != BookingStatus.Confirmed)
                return false;

            if (!await _employees.HasPermissionAsync(actorId, booking.VenueId, "CanScanTickets"))
                throw new UnauthorizedAccessException(
                    "You are not allowed to change booking status for this venue.");

            var now = DateTime.UtcNow;
            var oldStatus = booking.Status;

            booking.Status = newStatus;
            booking.UpdatedAt = now;
            booking.UpdatedBy = actorId;

            await _context.BookingStatusHistories.AddAsync(new BookingStatusHistory
            {
                BookingId = booking.Id,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedByUserId = changedByUserId ?? actorId,
                Reason = reason,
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
                    CreatedBy = actorId
                });

                await _context.SaveChangesAsync();

                await _qrTicketService.GenerateQrTicketAsync(
                    new GenerateQrTicketDto { BookingId = booking.Id });

                await transaction.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                return false;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            await _notificationService.SendNotificationAsync(new SendNotificationDto
            {
                UserId = actorId,
                Type = NotificationType.BookingConfirmed,
                Title = "Booking Confirmed",
                Message = $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} is confirmed.",
                RelatedEntityType = "Booking",
                RelatedEntityId = booking.Id
            });

            return true;
        }

        // =====================================================
        // HELPERS
        // =====================================================

        private async Task EnsureVenueOwnerAsync(int venueId, string action)
        {
            var currentUserId = _currentUser.UserId;

            if (!currentUserId.HasValue)
                throw new UnauthorizedAccessException(
                    $"You must be logged in to {action}.");

            var isOwner = await _context.Venues
                .AnyAsync(v =>
                    v.Id == venueId &&
                    v.OwnerId == currentUserId.Value);

            if (!isOwner)
                throw new UnauthorizedAccessException(
                    $"You are not authorized to {action} for this venue.");
        }

        /// <summary>
        /// Lazy expiry for one occurrence in its own short transaction (used by read paths / page open).
        /// </summary>
        private async Task<bool> ExpireStaleHoldsAsync(int sessionOccurrenceId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var freed = await BookingHoldExpiry.ExpireStaleHoldsAsync(
                    _context, sessionOccurrenceId, null, DateTime.UtcNow);

                if (freed == 0)
                {
                    await transaction.RollbackAsync();
                    return false;
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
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

        /// <summary>
        /// Booking -> WaitingList contract: ProcessAvailableCapacityAsync after a cancellation
        /// or an expired Hold. It runs after the commit, so it can never undo the booking operation.
        /// </summary>
        private async Task TriggerWaitingListAsync(int sessionOccurrenceId)
        {
            try
            {
                await _waitingList.Value.ProcessAvailableCapacityAsync(sessionOccurrenceId);
            }
            catch (Exception)
            {
                // Waiting-list processing is a best-effort side effect.
            }
        }
    }
}
