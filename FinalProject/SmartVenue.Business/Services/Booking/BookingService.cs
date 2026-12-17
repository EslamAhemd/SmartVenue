using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Payments;
using System.Text.Json;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.WaitingList;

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

        private readonly Lazy<IWaitingListService> _waitingList;

        private readonly Lazy<IPaymentService> _paymentService;

        private static readonly Expression<Func<SmartVenue.Business.Entities.BookingEntities.Booking, BookingDto>> ToDto = (SmartVenue.Business.Entities.BookingEntities.Booking b) => new BookingDto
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
            QrTicketId = ((b.QrTicket != null) ? ((int?)b.QrTicket.Id) : ((int?)null)),
            QrTicketStatus = ((b.QrTicket != null) ? b.QrTicket.Status.ToString() : null),
            Items = b.Items.Select((BookingItem i) => new BookingItemDto
            {
                SessionTicketTypeId = i.SessionTicketTypeId,
                TicketTypeName = i.SessionTicketType.Name,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                LineTotal = i.LineTotal
            }).ToList()
        };

        public BookingService(IAppDbContext context, ICurrentUserService currentUser, IQrTicketService qrTicketService, INotificationService notificationService, IVenueEmployeeService employees, IPlatformSettingsReader settings, Lazy<IWaitingListService> waitingList, Lazy<IPaymentService> paymentService)
        {
            _context = context;
            _currentUser = currentUser;
            _qrTicketService = qrTicketService;
            _notificationService = notificationService;
            _employees = employees;
            _settings = settings;
            _waitingList = waitingList;
            _paymentService = paymentService;
        }

        public async Task<BookingDto> CreateBookingAsync(int customerId, CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
            {
                throw new InvalidOperationException("Booking items are required.");
            }
            if (dto.Items.Any((CreateBookingItemDto i) => i.Quantity <= 0))
            {
                throw new InvalidOperationException("Ticket quantity must be greater than zero.");
            }
            if ((from i in dto.Items
                 group i by i.SessionTicketTypeId).Any((IGrouping<int, CreateBookingItemDto> g) => g.Count() > 1))
            {
                throw new InvalidOperationException("Duplicate ticket types are not allowed.");
            }
            bool isWalkIn = dto.Source == BookingSource.WalkIn;
            int? actingUserId = _currentUser.UserId;
            if (isWalkIn)
            {
                if (!actingUserId.HasValue)
                {
                    throw new UnauthorizedAccessException("You must be logged in.");
                }
                if (string.IsNullOrWhiteSpace(dto.WalkInName))
                {
                    throw new InvalidOperationException("Guest name is required.");
                }
            }
            for (int attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
            {
                await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        if (!isWalkIn && !(await _context.ApplicationUsers.AnyAsync((ApplicationUser u) => u.Id == customerId)))
                        {
                            throw new InvalidOperationException("Customer not found.");
                        }
                        SessionOccurrence occurrence = await _context.SessionOccurrences.Include((SessionOccurrence o) => o.VenueSession).ThenInclude((VenueSession s) => s.VenueOffering).Include((SessionOccurrence o) => o.Venue)
                            .ThenInclude((Venue v) => v.Policy)
                            .FirstOrDefaultAsync((SessionOccurrence o) => o.Id == dto.SessionOccurrenceId);
                        if (occurrence == null)
                        {
                            throw new InvalidOperationException("Session occurrence not found.");
                        }
                        if (isWalkIn && !(await _employees.HasPermissionAsync(actingUserId.Value, occurrence.VenueId, "CanRegisterWalkIn")))
                        {
                            throw new UnauthorizedAccessException("You are not allowed to register Walk-In bookings for this venue.");
                        }
                        DateTime now = DateTime.UtcNow;
                        int freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(_context, occurrence.Id, actingUserId, now);
                        if (occurrence.Status != SessionOccurrenceStatus.Open)
                        {
                            throw new InvalidOperationException("Session is not open for booking.");
                        }
                        if (!occurrence.VenueSession.IsActive)
                        {
                            throw new InvalidOperationException("Session is inactive.");
                        }
                        if (isWalkIn && !occurrence.VenueSession.VenueOffering.IsActive)
                        {
                            throw new InvalidOperationException("Venue offering is inactive.");
                        }
                        if (occurrence.EndAt <= VenueClock.Now)
                        {
                            throw new InvalidOperationException("Cannot book a session that has already ended.");
                        }
                        if (occurrence.VenueId != dto.VenueId || occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
                        {
                            throw new InvalidOperationException("Invalid venue or offering.");
                        }
                        int totalPeople = dto.Items.Sum((CreateBookingItemDto i) => i.Quantity);
                        VenuePolicy policy = occurrence.Venue?.Policy;
                        if (policy != null && totalPeople > policy.MaxPartySize)
                        {
                            throw new InvalidOperationException($"Party size cannot exceed the venue maximum of {policy.MaxPartySize} guests.");
                        }
                        if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
                        {
                            throw new InvalidOperationException("Not enough available capacity.");
                        }
                        List<int> ticketIds = dto.Items.Select((CreateBookingItemDto i) => i.SessionTicketTypeId).ToList();
                        List<SessionTicketType> ticketTypes = await _context.SessionTicketTypes.Where((SessionTicketType t) => ticketIds.Contains(t.Id) && t.VenueSessionId == occurrence.VenueSessionId && t.IsActive).ToListAsync();
                        if (ticketTypes.Count != ticketIds.Count)
                        {
                            throw new InvalidOperationException("Invalid or inactive ticket type.");
                        }
                        Dictionary<int, SessionTicketType> ticketLookup = ticketTypes.ToDictionary((SessionTicketType t) => t.Id);
                        List<BookingItem> items = new List<BookingItem>();
                        decimal totalAmount = 0m;
                        foreach (CreateBookingItemDto item in dto.Items)
                        {
                            SessionTicketType ticket = ticketLookup[item.SessionTicketTypeId];
                            decimal lineTotal = ticket.Price * (decimal)item.Quantity;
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
                        bool needsHold;
                        int holdMinutes;
                        if (dto.HoldMinutesOverride.HasValue)
                        {
                            needsHold = true;
                            holdMinutes = Math.Max(1, dto.HoldMinutesOverride.Value);
                        }
                        else
                        {
                            needsHold = totalAmount > 0m && (isWalkIn || (policy?.RequiresPayment ?? false));
                            int num = ((policy == null || policy.HoldMinutes <= 0) ? (await _settings.GetIntAsync("DefaultHoldMinutes", 15)) : policy.HoldMinutes);
                            holdMinutes = num;
                        }
                        int? historyActor = (isWalkIn ? actingUserId : new int?(actingUserId.GetValueOrDefault(customerId)));
                        SmartVenue.Business.Entities.BookingEntities.Booking booking = new SmartVenue.Business.Entities.BookingEntities.Booking
                        {
                            BookingCode = $"BK-{Guid.NewGuid():N}".ToUpperInvariant(),
                            CustomerId = (isWalkIn ? ((int?)null) : new int?(customerId)),
                            VenueId = occurrence.VenueId,
                            VenueOfferingId = dto.VenueOfferingId,
                            SessionOccurrenceId = occurrence.Id,
                            TotalPeople = totalPeople,
                            TotalAmount = totalAmount,
                            Source = (isWalkIn ? BookingSource.WalkIn : BookingSource.Online),
                            WalkInName = (isWalkIn ? dto.WalkInName.Trim() : null),
                            WalkInPhone = ((isWalkIn && !string.IsNullOrWhiteSpace(dto.WalkInPhone)) ? dto.WalkInPhone.Trim() : null),
                            Status = ((!needsHold) ? BookingStatus.Confirmed : BookingStatus.Pending),
                            HoldExpiresAt = (needsHold ? new DateTime?(now.AddMinutes(holdMinutes)) : ((DateTime?)null)),
                            CreatedAt = now,
                            CreatedBy = actingUserId
                        };
                        foreach (BookingItem item2 in items)
                        {
                            booking.Items.Add(item2);
                        }
                        occurrence.ReservedCount += totalPeople;
                        booking.StatusHistory.Add(new BookingStatusHistory
                        {
                            FromStatus = null,
                            ToStatus = booking.Status,
                            ChangedByUserId = historyActor,
                            Reason = (isWalkIn ? "Walk-In booking created" : (needsHold ? "Booking created - awaiting payment" : "Booking created")),
                            ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = actingUserId
                        });
                        await _context.Bookings.AddAsync(booking, default(CancellationToken));
                        await _context.SaveChangesAsync();
                        QrTicketDto generatedTicket = null;
                        if (!needsHold && !isWalkIn)
                        {
                            generatedTicket = await _qrTicketService.GenerateQrTicketAsync(new GenerateQrTicketDto
                            {
                                BookingId = booking.Id
                            });
                        }
                        await transaction.CommitAsync();
                        if (freedByExpiry > 0)
                        {
                            await TriggerWaitingListAsync(occurrence.Id);
                        }
                        BookingDto result = (await GetBookingByIdAsync(booking.Id)) ?? throw new InvalidOperationException("Could not retrieve the created booking.");
                        if (generatedTicket != null)
                        {
                            await _notificationService.SendNotificationAsync(new SendNotificationDto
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
                            throw new InvalidOperationException("Booking failed because the session capacity was changed by another request. Please try again.");
                        }
                        continue;
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                }
            }
            throw new InvalidOperationException("Booking failed because the session capacity was changed by another request. Please try again.");
        }

        public async Task<BookingDto?> UpdateBookingAsync(int bookingId, int customerId, UpdateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
            {
                throw new InvalidOperationException("Booking items are required.");
            }
            if (dto.Items.Any((CreateBookingItemDto i) => i.Quantity <= 0))
            {
                throw new InvalidOperationException("Ticket quantity must be greater than zero.");
            }
            if ((from i in dto.Items
                 group i by i.SessionTicketTypeId).Any((IGrouping<int, CreateBookingItemDto> g) => g.Count() > 1))
            {
                throw new InvalidOperationException("Duplicate ticket types are not allowed.");
            }
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync())
                {
                    try
                    {
                        SmartVenue.Business.Entities.BookingEntities.Booking booking = await _context.Bookings.Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Items).Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.SessionOccurrence).ThenInclude((SessionOccurrence o) => o.VenueSession)
                            .Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Venue)
                            .ThenInclude((Venue v) => v.Policy)
                            .FirstOrDefaultAsync((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Id == bookingId && b.CustomerId == (int?)customerId);
                        if (booking == null)
                        {
                            return null;
                        }
                        DateTime now = DateTime.UtcNow;
                        int freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(_context, booking.SessionOccurrenceId, customerId, now);
                        if (freedByExpiry > 0)
                        {
                            await _context.SaveChangesAsync();
                            await transaction.CommitAsync();
                            await TriggerWaitingListAsync(booking.SessionOccurrenceId);
                        }
                        if (booking.Status != BookingStatus.Pending || !booking.HoldExpiresAt.HasValue || booking.HoldExpiresAt <= now)
                        {
                            return null;
                        }
                        if (freedByExpiry > 0)
                        {
                            _context.ChangeTracker.Clear();
                            continue;
                        }
                        SessionOccurrence occurrence = booking.SessionOccurrence;
                        if (occurrence.Status != SessionOccurrenceStatus.Open || !occurrence.VenueSession.IsActive || occurrence.EndAt <= VenueClock.Now)
                        {
                            throw new InvalidOperationException("This session is no longer available for booking.");
                        }
                        int newTotalPeople = dto.Items.Sum((CreateBookingItemDto i) => i.Quantity);
                        if (booking.Venue?.Policy != null && newTotalPeople > booking.Venue.Policy.MaxPartySize)
                        {
                            throw new InvalidOperationException($"Party size cannot exceed the venue maximum of {booking.Venue.Policy.MaxPartySize} guests.");
                        }
                        int availableCapacity = occurrence.Capacity - occurrence.ReservedCount + booking.TotalPeople;
                        if (newTotalPeople > availableCapacity)
                        {
                            throw new InvalidOperationException("Not enough available capacity.");
                        }
                        List<int> ticketIds = dto.Items.Select((CreateBookingItemDto i) => i.SessionTicketTypeId).ToList();
                        List<SessionTicketType> ticketTypes = await _context.SessionTicketTypes.Where((SessionTicketType t) => ticketIds.Contains(t.Id) && t.VenueSessionId == occurrence.VenueSessionId && t.IsActive).ToListAsync();
                        if (ticketTypes.Count != ticketIds.Count)
                        {
                            throw new InvalidOperationException("Invalid or inactive ticket type.");
                        }
                        Dictionary<int, SessionTicketType> ticketLookup = ticketTypes.ToDictionary((SessionTicketType t) => t.Id);
                        decimal newTotalAmount = 0m;
                        _context.BookingItems.RemoveRange(booking.Items);
                        booking.Items.Clear();
                        foreach (CreateBookingItemDto item in dto.Items)
                        {
                            SessionTicketType ticket = ticketLookup[item.SessionTicketTypeId];
                            decimal lineTotal = ticket.Price * (decimal)item.Quantity;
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
                        occurrence.ReservedCount = occurrence.ReservedCount - booking.TotalPeople + newTotalPeople;
                        booking.TotalPeople = newTotalPeople;
                        booking.TotalAmount = newTotalAmount;
                        booking.UpdatedAt = now;
                        booking.UpdatedBy = _currentUser.UserId;
                        await _context.BookingStatusHistories.AddAsync(new BookingStatusHistory
                        {
                            BookingId = booking.Id,
                            FromStatus = BookingStatus.Pending,
                            ToStatus = BookingStatus.Pending,
                            ChangedByUserId = customerId,
                            Reason = "Pending booking updated by customer",
                            ChangedAt = now,
                            CreatedAt = now,
                            CreatedBy = _currentUser.UserId
                        }, default(CancellationToken));
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        return await GetBookingByIdAsync(booking.Id);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        await transaction.RollbackAsync();
                        _context.ChangeTracker.Clear();
                        if (attempt == 3)
                        {
                            throw new InvalidOperationException("Booking update failed because session capacity was changed by another request. Please try again.");
                        }
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                }
            }
            throw new InvalidOperationException("Booking update failed because session capacity was changed by another request. Please try again.");
        }

        public async Task<bool> CancelBookingAsync(int bookingId, int customerId)
        {
            int? occurrenceToProcess = null;
            string notifyMessage = null;
            bool result = false;
            int? refundIdToProcess = null;
            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    SmartVenue.Business.Entities.BookingEntities.Booking booking = await _context.Bookings.Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.SessionOccurrence).Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.QrTicket).Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Venue)
                        .ThenInclude((Venue v) => v.Policy)
                        .FirstOrDefaultAsync((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Id == bookingId && b.CustomerId == (int?)customerId);
                    if (booking == null)
                    {
                        return false;
                    }
                    DateTime now = DateTime.UtcNow;
                    SessionOccurrence occurrence = booking.SessionOccurrence;
                    int freedByExpiry = await BookingHoldExpiry.ExpireStaleHoldsAsync(_context, occurrence.Id, customerId, now);
                    if (booking.Status != BookingStatus.Confirmed && booking.Status != BookingStatus.Pending)
                    {
                        if (freedByExpiry <= 0)
                        {
                            return false;
                        }
                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();
                        occurrenceToProcess = occurrence.Id;
                    }
                    else
                    {
                        bool wasConfirmed = booking.Status == BookingStatus.Confirmed;
                        int cutoffMinutes = (booking.Venue?.Policy?.CancellationCutoffMinutes).GetValueOrDefault();
                        if (wasConfirmed && cutoffMinutes > 0 && VenueClock.Now > occurrence.StartAt.AddMinutes(-cutoffMinutes))
                        {
                            if (freedByExpiry <= 0)
                            {
                                return false;
                            }
                            await _context.SaveChangesAsync();
                            await transaction.CommitAsync();
                            occurrenceToProcess = occurrence.Id;
                        }
                        else
                        {
                            if (occurrence.ReservedCount < booking.TotalPeople)
                            {
                                throw new InvalidOperationException("Reserved count is inconsistent with the booking.");
                            }
                            BookingStatus oldStatus = booking.Status;
                            occurrence.ReservedCount -= booking.TotalPeople;
                            booking.Status = BookingStatus.Cancelled;
                            booking.CancelledAt = now;
                            booking.UpdatedAt = now;
                            booking.UpdatedBy = _currentUser.UserId;
                            foreach (PaymentTransaction payment in await _context.PaymentTransactions.Where((PaymentTransaction p) => p.BookingId == (int?)booking.Id && p.Status == PaymentStatus.Pending).ToListAsync())
                            {
                                payment.Status = PaymentStatus.Cancelled;
                                payment.UpdatedAt = now;
                                payment.UpdatedBy = _currentUser.UserId;
                            }
                            await _context.BookingStatusHistories.AddAsync(new BookingStatusHistory
                            {
                                BookingId = booking.Id,
                                FromStatus = oldStatus,
                                ToStatus = BookingStatus.Cancelled,
                                ChangedByUserId = customerId,
                                Reason = (wasConfirmed ? "Cancelled by customer" : "Hold released by customer"),
                                ChangedAt = now,
                                CreatedAt = now,
                                CreatedBy = _currentUser.UserId
                            }, default(CancellationToken));
                            // V3: refund a paid online payment according to the venue policy. The gateway is
                            // called after this transaction commits, so a gateway failure never keeps the seats.
                            if (wasConfirmed)
                            {
                                var paid = await _context.PaymentTransactions
                                    .Where(p => p.BookingId == (int?)booking.Id && p.Method == PaymentMethod.Online &&
                                                (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded))
                                    .OrderByDescending(p => p.PaidAt)
                                    .FirstOrDefaultAsync();
                                var refundPolicy = booking.Venue?.Policy;
                                if (paid != null && refundPolicy != null && refundPolicy.RefundPolicyType != RefundPolicyType.None)
                                {
                                    decimal percent = RefundCalculator.Percent(
                                        refundPolicy.RefundPolicyType, refundPolicy.FullRefundCutoffMinutes,
                                        refundPolicy.PartialRefundPercent, occurrence.StartAt, VenueClock.Now);
                                    decimal amount = decimal.Round(paid.Amount * percent / 100m, 2);
                                    if (amount > 0)
                                    {
                                        var refund = await _paymentService.Value.RefundPaymentAsync(
                                            paid.Id, amount, "Booking cancelled by customer.",
                                            JsonSerializer.Serialize(new
                                            {
                                                refundPolicy.RefundPolicyType,
                                                refundPolicy.FullRefundCutoffMinutes,
                                                refundPolicy.PartialRefundPercent,
                                                refundPercent = percent,
                                                CalculatedAtUtc = DateTime.UtcNow
                                            }));
                                        refundIdToProcess = refund.Id;
                                    }
                                }
                            }

                            await _context.SaveChangesAsync();
                            if (booking.QrTicket != null && booking.QrTicket.Status == TicketStatus.Active)
                            {
                                await _qrTicketService.RevokeQrTicketAsync(booking.QrTicket.Id);
                            }
                            await transaction.CommitAsync();
                            result = true;
                            occurrenceToProcess = occurrence.Id;
                            if (wasConfirmed)
                            {
                                notifyMessage = $"Your booking {booking.BookingCode} at {booking.Venue?.Name ?? "the venue"} has been cancelled.";
                            }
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
            if (refundIdToProcess.HasValue)
            {
                try
                {
                    await _paymentService.Value.RetryRefundAsync(refundIdToProcess.Value);
                }
                catch (Exception)
                {
                    // The booking is already cancelled; the refund stays Pending for an admin retry.
                }
            }
            if (occurrenceToProcess.HasValue)
            {
                await TriggerWaitingListAsync(occurrenceToProcess.Value);
            }
            return result;
        }

        public async Task<BookingDto?> GetBookingByIdAsync(int bookingId)
        {
            await ExpireStaleHoldsWhereAsync(_context.Bookings.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Id == bookingId));
            return await (from b in _context.Bookings.AsNoTracking()
                          where b.Id == bookingId
                          select b).Select(ToDto).FirstOrDefaultAsync();
        }

        public async Task<List<BookingDto>> GetCustomerBookingsAsync(int customerId)
        {
            await ExpireStaleHoldsWhereAsync(_context.Bookings.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.CustomerId == (int?)customerId));
            return await (from b in _context.Bookings.AsNoTracking()
                          where b.CustomerId == (int?)customerId
                          orderby b.CreatedAt descending
                          select b).Select(ToDto).ToListAsync();
        }

        public async Task<BookingStatsDto> GetBookingStatsAsync(int venueId, DateTime? from = null, DateTime? to = null)
        {
            await EnsureVenueOwnerAsync(venueId, "view booking statistics");
            IQueryable<SmartVenue.Business.Entities.BookingEntities.Booking> query = from b in _context.Bookings.AsNoTracking()
                                                                                     where b.VenueId == venueId
                                                                                     select b;
            if (from.HasValue)
            {
                query = query.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.CreatedAt >= from.Value);
            }
            if (to.HasValue)
            {
                query = query.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.CreatedAt <= to.Value);
            }
            var statusCounts = await (from b in query
                                      group b by b.Status into g
                                      select new
                                      {
                                          Status = g.Key,
                                          Count = g.Count()
                                      }).ToListAsync();
            DateTime now = DateTime.UtcNow;
            DateTime localNow = VenueClock.Now;
            int noShowCount = await query.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Status == BookingStatus.Confirmed && b.SessionOccurrence.EndAt < localNow && !b.Visits.Any()).CountAsync();
            int walkInCount = await query.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Source == BookingSource.WalkIn).CountAsync();
            BookingStatsDto stats = new BookingStatsDto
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
                }
            }
            stats.ConfirmedBookings = Math.Max(0, stats.ConfirmedBookings - noShowCount);
            return stats;
        }

        public async Task<List<BookingDto>> GetVenueBookingsAsync(int venueId)
        {
            await EnsureVenueOwnerAsync(venueId, "view bookings");
            await ExpireStaleHoldsWhereAsync(_context.Bookings.Where((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.VenueId == venueId));
            return await (from b in _context.Bookings.AsNoTracking()
                          where b.VenueId == venueId
                          orderby b.CreatedAt descending
                          select b).Select(ToDto).ToListAsync();
        }

        public async Task<int> GetAvailableCapacityAsync(int sessionOccurrenceId)
        {
            await ExpireStaleHoldsAsync(sessionOccurrenceId);
            SessionOccurrence occurrence = await _context.SessionOccurrences.AsNoTracking().FirstOrDefaultAsync((SessionOccurrence o) => o.Id == sessionOccurrenceId);
            if (occurrence == null)
            {
                throw new InvalidOperationException($"SessionOccurrence with ID {sessionOccurrenceId} not found.");
            }
            return Math.Max(0, occurrence.Capacity - occurrence.ReservedCount);
        }

        public async Task<bool> ValidateBookingAsync(CreateBookingDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0)
            {
                return false;
            }
            if (dto.Items.Any((CreateBookingItemDto i) => i.Quantity <= 0))
            {
                return false;
            }
            if ((from i in dto.Items
                 group i by i.SessionTicketTypeId).Any((IGrouping<int, CreateBookingItemDto> g) => g.Count() > 1))
            {
                return false;
            }
            await ExpireStaleHoldsAsync(dto.SessionOccurrenceId);
            SessionOccurrence occurrence = await _context.SessionOccurrences.AsNoTracking().Include((SessionOccurrence o) => o.VenueSession).Include((SessionOccurrence o) => o.Venue)
                .ThenInclude((Venue v) => v.Policy)
                .FirstOrDefaultAsync((SessionOccurrence o) => o.Id == dto.SessionOccurrenceId);
            if (occurrence == null)
            {
                return false;
            }
            if (occurrence.Status != SessionOccurrenceStatus.Open)
            {
                return false;
            }
            if (!occurrence.VenueSession.IsActive)
            {
                return false;
            }
            if (occurrence.EndAt <= VenueClock.Now)
            {
                return false;
            }
            if (occurrence.VenueId != dto.VenueId || occurrence.VenueSession.VenueOfferingId != dto.VenueOfferingId)
            {
                return false;
            }
            int totalPeople = dto.Items.Sum((CreateBookingItemDto i) => i.Quantity);
            if (occurrence.Venue?.Policy != null && totalPeople > occurrence.Venue.Policy.MaxPartySize)
            {
                return false;
            }
            if (totalPeople > occurrence.Capacity - occurrence.ReservedCount)
            {
                return false;
            }
            List<int> ticketTypeIds = dto.Items.Select((CreateBookingItemDto i) => i.SessionTicketTypeId).ToList();
            return await _context.SessionTicketTypes.Where((SessionTicketType t) => ticketTypeIds.Contains(t.Id) && t.VenueSessionId == occurrence.VenueSessionId && t.IsActive).CountAsync() == ticketTypeIds.Count;
        }

        public async Task<bool> ChangeBookingStatusAsync(int bookingId, BookingStatus newStatus, int? changedByUserId, string? reason)
        {
            int actorId = _currentUser.UserId ?? throw new UnauthorizedAccessException("You must be logged in.");
            if (!Enum.IsDefined(typeof(BookingStatus), newStatus))
            {
                return false;
            }
            if (newStatus != BookingStatus.Confirmed && newStatus != BookingStatus.Completed)
            {
                return false;
            }
            SmartVenue.Business.Entities.BookingEntities.Booking booking = await _context.Bookings.Include((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Venue).ThenInclude((Venue v) => v.Policy).FirstOrDefaultAsync((SmartVenue.Business.Entities.BookingEntities.Booking b) => b.Id == bookingId);
            if (booking == null)
            {
                return false;
            }
            if (newStatus == BookingStatus.Confirmed)
            {
                return await ConfirmFreeHoldAsync(booking, actorId, reason);
            }
            if (booking.Status != BookingStatus.Confirmed)
            {
                return false;
            }
            if (!(await _employees.HasPermissionAsync(actorId, booking.VenueId, "CanScanTickets")))
            {
                throw new UnauthorizedAccessException("You are not allowed to change booking status for this venue.");
            }
            DateTime now = DateTime.UtcNow;
            BookingStatus oldStatus = booking.Status;
            booking.Status = newStatus;
            booking.UpdatedAt = now;
            booking.UpdatedBy = actorId;
            await _context.BookingStatusHistories.AddAsync(new BookingStatusHistory
            {
                BookingId = booking.Id,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedByUserId = (changedByUserId ?? actorId),
                Reason = reason,
                ChangedAt = now,
                CreatedAt = now,
                CreatedBy = actorId
            }, default(CancellationToken));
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

        private async Task<bool> ConfirmFreeHoldAsync(SmartVenue.Business.Entities.BookingEntities.Booking booking, int actorId, string? reason)
        {
            if (booking.CustomerId != actorId)
            {
                throw new UnauthorizedAccessException("Only the booking owner can confirm this booking.");
            }
            if (booking.Status != BookingStatus.Pending)
            {
                return false;
            }
            Venue venue = booking.Venue;
            if (venue != null && venue.Policy?.RequiresPayment == true && booking.TotalAmount > 0m)
            {
                throw new InvalidOperationException("This booking must be paid before it is confirmed.");
            }
            DateTime now = DateTime.UtcNow;
            if (!booking.HoldExpiresAt.HasValue || booking.HoldExpiresAt.Value <= now)
            {
                int occurrenceId = booking.SessionOccurrenceId;
                _context.ChangeTracker.Clear();
                await ExpireStaleHoldsAsync(occurrenceId);
                return false;
            }
            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync())
            {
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
                        Reason = (reason ?? "Hold confirmed"),
                        ChangedAt = now,
                        CreatedAt = now,
                        CreatedBy = actorId
                    }, default(CancellationToken));
                    await _context.SaveChangesAsync();
                    await _qrTicketService.GenerateQrTicketAsync(new GenerateQrTicketDto
                    {
                        BookingId = booking.Id
                    });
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
        }

        private async Task EnsureVenueOwnerAsync(int venueId, string action)
        {
            int? currentUserId = _currentUser.UserId;
            if (!currentUserId.HasValue)
            {
                throw new UnauthorizedAccessException("You must be logged in to " + action + ".");
            }
            if (!(await _context.Venues.AnyAsync((Venue v) => v.Id == venueId && v.OwnerId == currentUserId.Value)))
            {
                throw new UnauthorizedAccessException("You are not authorized to " + action + " for this venue.");
            }
        }

        private async Task<bool> ExpireStaleHoldsAsync(int sessionOccurrenceId)
        {
            await using (IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    if (await BookingHoldExpiry.ExpireStaleHoldsAsync(_context, sessionOccurrenceId, null, DateTime.UtcNow) == 0)
                    {
                        await transaction.RollbackAsync();
                        return false;
                    }
                    await _context.SaveChangesAsync();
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
            }
            await TriggerWaitingListAsync(sessionOccurrenceId);
            return true;
        }

        private async Task ExpireStaleHoldsWhereAsync(IQueryable<SmartVenue.Business.Entities.BookingEntities.Booking> scope)
        {
            DateTime now = DateTime.UtcNow;
            foreach (int occurrenceId in await (from b in scope.AsNoTracking()
                                                where b.Status == BookingStatus.Pending && b.HoldExpiresAt != null && b.HoldExpiresAt <= now
                                                select b.SessionOccurrenceId).Distinct().ToListAsync())
            {
                await ExpireStaleHoldsAsync(occurrenceId);
            }
        }

        private async Task TriggerWaitingListAsync(int sessionOccurrenceId)
        {
            try
            {
                await _waitingList.Value.ProcessAvailableCapacityAsync(sessionOccurrenceId);
            }
            catch (Exception)
            {
            }
        }

        // ---- V3: background maintenance (called by MaintenanceWorker) ----

        public async Task<int> ExpireStaleBookingsAsync()
        {
            DateTime now = DateTime.UtcNow;
            List<int> occurrenceIds = await _context.Bookings.AsNoTracking()
                .Where(b => b.Status == BookingStatus.Pending && b.HoldExpiresAt != null && b.HoldExpiresAt <= now)
                .Select(b => b.SessionOccurrenceId)
                .Distinct()
                .ToListAsync();

            int processed = 0;
            foreach (int occurrenceId in occurrenceIds)
            {
                if (await ExpireStaleHoldsAsync(occurrenceId))
                    processed++;
            }
            return processed;
        }

        public async Task<int> MarkNoShowsAsync()
        {
            DateTime now = DateTime.UtcNow;
            DateTime localNow = VenueClock.Now;
            var noShows = await _context.Bookings
                .Where(b => b.Status == BookingStatus.Confirmed && b.SessionOccurrence.EndAt < localNow && !b.Visits.Any())
                .ToListAsync();

            foreach (var booking in noShows)
            {
                booking.Status = BookingStatus.NoShow;
                booking.UpdatedAt = now;
                _context.BookingStatusHistories.Add(new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = BookingStatus.Confirmed,
                    ToStatus = BookingStatus.NoShow,
                    ChangedByUserId = null,
                    Reason = "Session ended without a recorded visit.",
                    ChangedAt = now,
                    CreatedAt = now
                });
            }

            if (noShows.Count > 0)
                await _context.SaveChangesAsync();

            return noShows.Count;
        }
    }

    /// <summary>
    /// Lazy expiry of Pending holds (V2 decision: no Background Jobs).
    /// Runs INSIDE the caller's transaction: it only changes tracked entities, the caller calls SaveChanges.
    /// Used by BookingService (create / update / cancel / page open) and PaymentService (create / confirm).
    /// Both live in Member 2's module, so this helper does not break the module boundary rule.
    /// </summary>
    internal static class BookingHoldExpiry
    {
        /// <returns>Number of seats returned to the SessionOccurrence.</returns>
        public static async Task<int> ExpireStaleHoldsAsync(
            IAppDbContext context,
            int sessionOccurrenceId,
            int? actorUserId,
            DateTime now)
        {
            var stale = await context.Bookings
                .Include(b => b.SessionOccurrence)
                .Where(b =>
                    b.SessionOccurrenceId == sessionOccurrenceId &&
                    b.Status == BookingStatus.Pending &&
                    b.HoldExpiresAt != null &&
                    b.HoldExpiresAt <= now)
                .ToListAsync();

            if (stale.Count == 0)
                return 0;

            var staleIds = stale.Select(b => b.Id).ToList();

            // A payment that was never completed must not stay Pending.
            var pendingPayments = await context.PaymentTransactions
                .Where(p =>
                    p.BookingId != null &&
                    staleIds.Contains(p.BookingId.Value) &&
                    p.Status == PaymentStatus.Pending)
                .ToListAsync();

            foreach (var payment in pendingPayments)
            {
                payment.Status = PaymentStatus.Cancelled;
                payment.UpdatedAt = now;
                payment.UpdatedBy = actorUserId;
            }

            var freed = 0;

            foreach (var booking in stale)
            {
                var occurrence = booking.SessionOccurrence;

                occurrence.ReservedCount = Math.Max(
                    0,
                    occurrence.ReservedCount - booking.TotalPeople);

                freed += booking.TotalPeople;

                booking.Status = BookingStatus.Expired;
                booking.UpdatedAt = now;
                booking.UpdatedBy = actorUserId;

                context.BookingStatusHistories.Add(new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = BookingStatus.Pending,
                    ToStatus = BookingStatus.Expired,
                    ChangedByUserId = actorUserId,
                    Reason = "Payment hold expired.",
                    ChangedAt = now,
                    CreatedAt = now,
                    CreatedBy = actorUserId
                });
            }

            return freed;
        }
    }
}
