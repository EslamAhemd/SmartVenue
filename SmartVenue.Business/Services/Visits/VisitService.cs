using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Occupancy;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Visits
{
    public class VisitService : IVisitService
    {
        private readonly IAppDbContext _db;

        private readonly ICurrentUserService _currentUser;

        private readonly ISubscriptionService _subscriptionService;

        private readonly IVenueEmployeeService _employees;

        private readonly IOccupancyNotifier _occupancyNotifier;

        public VisitService(IAppDbContext db, ICurrentUserService currentUser, ISubscriptionService subscriptionService, IVenueEmployeeService employees, IOccupancyNotifier occupancyNotifier)
        {
            _occupancyNotifier = occupancyNotifier;
            _db = db;
            _currentUser = currentUser;
            _subscriptionService = subscriptionService;
            _employees = employees;
        }

        public async Task<VisitDto> CheckInAsync(CheckInDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
            {
                throw new InvalidOperationException("QR token is required.");
            }
            if (!_currentUser.UserId.HasValue)
            {
                throw new UnauthorizedAccessException("User is not logged in.");
            }
            int userId = _currentUser.UserId.Value;
            string tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dto.Token)));
            await using (IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync())
            {
                QrTicket ticketLookup = await _db.QrTickets.AsNoTracking().FirstOrDefaultAsync((QrTicket x) => x.TicketCodeHash == tokenHash);
                if (ticketLookup == null)
                {
                    throw new InvalidOperationException("Invalid QR ticket.");
                }
                await EnsureCanScanAsync(userId, ticketLookup.VenueId, dto.EntryMethod);
                await LockVenueAsync(ticketLookup.VenueId);
                QrTicket ticket = await _db.QrTickets.Include((QrTicket x) => x.Booking).ThenInclude((SmartVenue.Business.Entities.BookingEntities.Booking x) => x.SessionOccurrence).Include((QrTicket x) => x.CustomerSubscription)
                    .FirstOrDefaultAsync((QrTicket x) => x.Id == ticketLookup.Id);
                if (ticket == null)
                {
                    throw new InvalidOperationException("QR ticket not found.");
                }
                if (ticket.Status != TicketStatus.Active)
                {
                    throw new InvalidOperationException("QR ticket is not active or has already been used.");
                }
                DateTime now = DateTime.UtcNow;
                if (ticket.ExpiresAt.HasValue && ticket.ExpiresAt.Value <= now)
                {
                    throw new InvalidOperationException("QR ticket has expired.");
                }
                bool isSubscription = ticket.TicketType == TicketType.Subscription;
                SmartVenue.Business.Entities.BookingEntities.Booking booking = ticket.Booking;
                CustomerSubscription subscription = ticket.CustomerSubscription;
                int venueId;
                int partySize;
                int? bookingId;
                int? sessionOccurrenceId;
                if (isSubscription)
                {
                    if (subscription == null || ticket.CustomerSubscriptionId != subscription.Id || ticket.BookingId.HasValue)
                    {
                        throw new InvalidOperationException("Invalid subscription QR ticket.");
                    }
                    if (subscription.VenueId != ticket.VenueId)
                    {
                        throw new InvalidOperationException("Subscription does not match the ticket venue.");
                    }
                    if (!(await _subscriptionService.ValidateSubscriptionAsync(subscription.Id, ticket.VenueId)))
                    {
                        throw new InvalidOperationException("Subscription is invalid, expired, inactive, or has no remaining uses.");
                    }
                    venueId = subscription.VenueId;
                    partySize = 1;
                    bookingId = null;
                    sessionOccurrenceId = null;
                }
                else
                {
                    if (ticket.TicketType != TicketType.Booking && ticket.TicketType != TicketType.WalkIn)
                    {
                        throw new InvalidOperationException("Unsupported QR ticket type.");
                    }
                    if (booking == null || ticket.BookingId != booking.Id || ticket.CustomerSubscriptionId.HasValue)
                    {
                        throw new InvalidOperationException("Invalid booking QR ticket.");
                    }
                    if (booking.VenueId != ticket.VenueId)
                    {
                        throw new InvalidOperationException("Booking does not match the ticket venue.");
                    }
                    if (booking.Status != BookingStatus.Confirmed)
                    {
                        throw new InvalidOperationException("Booking is not confirmed.");
                    }
                    if (booking.TotalPeople <= 0)
                    {
                        throw new InvalidOperationException("Booking party size is invalid.");
                    }
                    SessionOccurrence occurrence = booking.SessionOccurrence;
                    if (occurrence == null || occurrence.VenueId != booking.VenueId)
                    {
                        throw new InvalidOperationException("Booking session does not match its venue.");
                    }
                    if (occurrence.Status != SessionOccurrenceStatus.Open)
                    {
                        throw new InvalidOperationException("This session is not open.");
                    }
                    var localNow = VenueClock.Now;
                    if (localNow < occurrence.StartAt || localNow >= occurrence.EndAt)
                    {
                        throw new InvalidOperationException("Check-in is allowed only during the session time.");
                    }
                    venueId = booking.VenueId;
                    partySize = booking.TotalPeople;
                    bookingId = booking.Id;
                    sessionOccurrenceId = occurrence.Id;
                }
                int? totalCapacity = await (from x in _db.Venues.AsNoTracking()
                                            where x.Id == venueId
                                            select x).Select(x => (int?)x.TotalCapacity).FirstOrDefaultAsync();
                if (!totalCapacity.HasValue)
                {
                    throw new InvalidOperationException("Venue not found.");
                }
                if (await _db.Visits.AnyAsync((Visit x) => x.QrTicketId == ticket.Id && x.Status == VisitStatus.InProgress))
                {
                    throw new InvalidOperationException("This QR ticket already has an active visit.");
                }
                int newOccupancy = await GetOpenOccupancyAsync(venueId) + partySize;
                if (newOccupancy > totalCapacity.Value)
                {
                    throw new InvalidOperationException("Venue capacity would be exceeded.");
                }
                int? employeeId = await ResolveVenueEmployeeIdAsync(userId, venueId);
                Visit visit = new Visit
                {
                    QrTicketId = ticket.Id,
                    BookingId = bookingId,
                    CustomerSubscriptionId = (isSubscription ? new int?(subscription.Id) : ((int?)null)),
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
                if (isSubscription && !(await _subscriptionService.ConsumeSubscriptionUseAsync(subscription.Id, venueId)))
                {
                    throw new InvalidOperationException("Could not consume the subscription use. Please try again.");
                }
                await _db.SaveChangesAsync();
                _db.OccupancyRecords.Add(new OccupancyRecord
                {
                    VenueId = venueId,
                    VisitId = visit.Id,
                    OccupancyCount = newOccupancy,
                    Delta = partySize,
                    RecordedAt = now,
                    CreatedAt = now,
                    CreatedBy = userId
                });
                await _db.SaveChangesAsync();
                await transaction.CommitAsync();
                await _occupancyNotifier.PublishAsync(visit.VenueId);
                return MapToDto(visit);
            }
        }

        public async Task<VisitDto> CheckOutAsync(CheckOutDto dto)
        {
            if (!_currentUser.UserId.HasValue)
            {
                throw new UnauthorizedAccessException("User is not logged in.");
            }
            int userId = _currentUser.UserId.Value;
            await using (IDbContextTransaction transaction = await _db.Database.BeginTransactionAsync())
            {
                Visit visitLookup = await _db.Visits.AsNoTracking().FirstOrDefaultAsync((Visit x) => x.Id == dto.VisitId);
                if (visitLookup == null)
                {
                    throw new InvalidOperationException("Visit not found.");
                }
                await EnsureCanScanAsync(userId, visitLookup.VenueId, EntryMethod.QrScan);
                await LockVenueAsync(visitLookup.VenueId);
                Visit visit = await _db.Visits.FirstOrDefaultAsync((Visit x) => x.Id == dto.VisitId);
                if (visit == null)
                {
                    throw new InvalidOperationException("Visit not found.");
                }
                if (visit.Status != VisitStatus.InProgress)
                {
                    throw new InvalidOperationException("This visit is not active.");
                }
                int currentOccupancy = await GetOpenOccupancyAsync(visit.VenueId);
                if (currentOccupancy < visit.PartySize)
                {
                    throw new InvalidOperationException("Occupancy data is inconsistent.");
                }
                DateTime now = DateTime.UtcNow;
                visit.Status = VisitStatus.Completed;
                visit.CheckOutAt = now;
                Visit visit2 = visit;
                visit2.CheckedOutByEmployeeId = await ResolveVenueEmployeeIdAsync(userId, visit.VenueId);
                visit.ExitMethod = ExitMethod.QrScan;
                visit.UpdatedAt = now;
                visit.UpdatedBy = userId;
                _db.OccupancyRecords.Add(new OccupancyRecord
                {
                    VenueId = visit.VenueId,
                    VisitId = visit.Id,
                    OccupancyCount = currentOccupancy - visit.PartySize,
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
        }

        public async Task<VisitDto?> GetVisitByIdAsync(int visitId)
        {
            Visit visit = await _db.Visits.AsNoTracking().FirstOrDefaultAsync((Visit x) => x.Id == visitId);
            if (visit == null)
            {
                return null;
            }
            if (!(await IsStaffOfVenueAsync(visit.VenueId)))
            {
                return null;
            }
            return MapToDto(visit);
        }

        public async Task<IReadOnlyList<VisitDto>> GetActiveVisitsByVenueAsync(int venueId)
        {
            if (!(await IsStaffOfVenueAsync(venueId)))
            {
                throw new UnauthorizedAccessException("You are not an active employee of this venue.");
            }
            return (await (from x in _db.Visits.AsNoTracking()
                           where x.VenueId == venueId && x.Status == VisitStatus.InProgress
                           orderby x.CheckInAt descending
                           select x).ToListAsync()).Select(MapToDto).ToList();
        }

        public async Task<IReadOnlyList<VisitDto>> GetVenueVisitsAsync(int venueId, DateTime? from = null, DateTime? to = null)
        {
            if (!(await IsStaffOfVenueAsync(venueId)))
            {
                throw new UnauthorizedAccessException("You are not an active employee of this venue.");
            }
            IQueryable<Visit> query = from x in _db.Visits.AsNoTracking()
                                      where x.VenueId == venueId
                                      select x;
            if (from.HasValue)
            {
                query = query.Where((Visit x) => x.CheckInAt >= from.Value);
            }
            if (to.HasValue)
            {
                query = query.Where((Visit x) => x.CheckInAt <= to.Value);
            }
            return (await query.OrderByDescending((Visit x) => x.CheckInAt).ToListAsync()).Select(MapToDto).ToList();
        }

        public async Task<int> GetCurrentOccupancyAsync(int venueId)
        {
            if (!(await IsStaffOfVenueAsync(venueId)))
            {
                throw new UnauthorizedAccessException("You are not an active employee of this venue.");
            }
            return await GetOpenOccupancyAsync(venueId);
        }

        public async Task<int> GetVenueCapacityAsync(int venueId)
        {
            if (venueId <= 0)
            {
                throw new ArgumentException("Invalid venue ID.");
            }
            if (!(await IsStaffOfVenueAsync(venueId)))
            {
                throw new UnauthorizedAccessException("You are not an active employee of this venue.");
            }
            int? capacity = await _db.Venues.Where((Venue x) => x.Id == venueId).Select(x => (int?)x.TotalCapacity).FirstOrDefaultAsync();
            if (!capacity.HasValue)
            {
                throw new InvalidOperationException("Venue not found.");
            }
            return capacity.Value;
        }

        public async Task<bool> HasCompletedVisitAsync(int customerId, int venueId, int visitId)
        {
            return await _db.Visits.AsNoTracking().AnyAsync((Visit v) => v.Id == visitId && v.VenueId == venueId && (int)v.Status == 1 && ((v.Booking != null && v.Booking.CustomerId == (int?)customerId) || (v.CustomerSubscription != null && v.CustomerSubscription.CustomerId == customerId)));
        }

        public async Task<VisitStatsDto> GetVisitStatsAsync(int venueId, DateTime? from = null, DateTime? to = null)
        {
            int userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User is not logged in.");
            bool flag = _currentUser.IsInRole("PlatformAdmin");
            bool flag2 = flag;
            if (!flag2)
            {
                flag2 = await _employees.HasPermissionAsync(userId, venueId, "CanScanTickets");
            }
            if (!flag2)
            {
                throw new UnauthorizedAccessException("You are not allowed to view visit statistics for this venue.");
            }
            IQueryable<Visit> query = from v in _db.Visits.AsNoTracking()
                                      where v.VenueId == venueId
                                      select v;
            if (from.HasValue)
            {
                query = query.Where((Visit v) => v.CheckInAt >= from.Value);
            }
            if (to.HasValue)
            {
                query = query.Where((Visit v) => v.CheckInAt <= to.Value);
            }
            int total = await query.CountAsync();
            int subscriptionVisits = await query.CountAsync((Visit v) => v.CustomerSubscriptionId != (int?)null);
            double num = ((total != 0) ? (await query.AverageAsync((Visit v) => v.PartySize)) : 0.0);
            double average = num;
            return new VisitStatsDto
            {
                VenueId = venueId,
                TotalVisits = total,
                SubscriptionVisits = subscriptionVisits,
                AveragePartySize = Math.Round(average, 2)
            };
        }

        private async Task EnsureCanScanAsync(int userId, int venueId, EntryMethod entryMethod)
        {
            bool allowed = await _employees.HasPermissionAsync(userId, venueId, "CanScanTickets");
            if (!allowed && entryMethod == EntryMethod.WalkIn)
            {
                allowed = await _employees.HasPermissionAsync(userId, venueId, "CanRegisterWalkIn");
            }
            if (!allowed)
            {
                throw new UnauthorizedAccessException("You are not allowed to scan tickets for this venue.");
            }
        }

        private async Task LockVenueAsync(int venueId)
        {
            if (await _db.Venues.Where((Venue x) => x.Id == venueId).ExecuteUpdateAsync((UpdateSettersBuilder<Venue> setters) =>
            {
                setters.SetProperty(x => x.Name, x => x.Name);
            }) == 0)
            {
                throw new InvalidOperationException("Venue not found.");
            }
        }

        private async Task<bool> IsStaffOfVenueAsync(int venueId)
        {
            if (!_currentUser.UserId.HasValue)
            {
                return false;
            }
            return await _employees.HasPermissionAsync(_currentUser.UserId.Value, venueId, "CanScanTickets");
        }

        private async Task<int?> ResolveVenueEmployeeIdAsync(int userId, int venueId)
        {
            return await (from e in _db.VenueEmployees.AsNoTracking()
                          where e.UserId == userId && e.VenueId == venueId && e.IsActive
                          select e).Select(e => (int?)e.Id).FirstOrDefaultAsync();
        }

        private async Task<int> GetOpenOccupancyAsync(int venueId)
        {
            return (await _db.Visits.Where((Visit x) => x.VenueId == venueId && x.Status == VisitStatus.InProgress).SumAsync(x => (int?)x.PartySize)).GetValueOrDefault();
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
