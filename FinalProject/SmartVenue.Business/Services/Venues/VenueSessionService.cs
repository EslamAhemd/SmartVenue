using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueSessionService : IVenueSessionService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public VenueSessionService(IAppDbContext context, ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        public async Task<VenueSessionDto> CreateVenueSessionAsync(CreateVenueSessionDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == dto.VenueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {dto.VenueId} does not exist.");

            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o => o.Id == dto.VenueOfferingId && o.VenueId == dto.VenueId);
            if (offering == null)
                throw new InvalidOperationException($"VenueOffering with ID {dto.VenueOfferingId} does not belong to this venue.");

            var session = new VenueSession
            {
                VenueId = dto.VenueId,
                VenueOfferingId = dto.VenueOfferingId,
                Name = dto.Name.Trim(),
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                DaysOfWeek = dto.DaysOfWeek,
                DefaultCapacity = dto.DefaultCapacity,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueSessions.AddAsync(session);
            await _context.SaveChangesAsync();

            // Auto-create a default standard ticket type using the offering price
            var defaultTicket = new SessionTicketType
            {
                VenueSessionId = session.Id,
                Name = "Standard Pass",
                Price = offering.BasePrice,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };
            await _context.SessionTicketTypes.AddAsync(defaultTicket);
            await _context.SaveChangesAsync();

            return new VenueSessionDto
            {
                Id = session.Id,
                VenueId = session.VenueId,
                VenueOfferingId = session.VenueOfferingId,
                OfferingName = offering.Name,
                Name = session.Name,
                StartTime = session.StartTime,
                EndTime = session.EndTime,
                DaysOfWeek = session.DaysOfWeek,
                DefaultCapacity = session.DefaultCapacity,
                IsActive = session.IsActive,
                TicketTypes = new List<SessionTicketTypeDto>
                {
                    new()
                    {
                        Id = defaultTicket.Id,
                        VenueSessionId = defaultTicket.VenueSessionId,
                        Name = defaultTicket.Name,
                        Price = defaultTicket.Price,
                        IsActive = defaultTicket.IsActive
                    }
                }
            };
        }

        public async Task<VenueSessionDto?> UpdateVenueSessionAsync(int sessionId, UpdateVenueSessionDto dto)
        {
            var session = await _context.VenueSessions
                .Include(s => s.VenueOffering)
                .Include(s => s.TicketTypes)
                .FirstOrDefaultAsync(s => s.Id == sessionId);

            if (session == null)
                return null;

            session.VenueOfferingId = dto.VenueOfferingId;
            session.Name = dto.Name.Trim();
            session.StartTime = dto.StartTime;
            session.EndTime = dto.EndTime;
            session.DaysOfWeek = dto.DaysOfWeek;
            session.DefaultCapacity = dto.DefaultCapacity;
            session.IsActive = dto.IsActive;
            session.UpdatedAt = DateTime.UtcNow;
            session.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            return new VenueSessionDto
            {
                Id = session.Id,
                VenueId = session.VenueId,
                VenueOfferingId = session.VenueOfferingId,
                OfferingName = session.VenueOffering?.Name ?? string.Empty,
                Name = session.Name,
                StartTime = session.StartTime,
                EndTime = session.EndTime,
                DaysOfWeek = session.DaysOfWeek,
                DefaultCapacity = session.DefaultCapacity,
                IsActive = session.IsActive,
                TicketTypes = session.TicketTypes.Select(t => new SessionTicketTypeDto
                {
                    Id = t.Id,
                    VenueSessionId = t.VenueSessionId,
                    Name = t.Name,
                    Price = t.Price,
                    IsActive = t.IsActive
                }).ToList()
            };
        }

        public async Task<bool> DeleteVenueSessionAsync(int sessionId)
        {
            var session = await _context.VenueSessions
                .FirstOrDefaultAsync(s => s.Id == sessionId);

            if (session == null)
                return false;

            _context.VenueSessions.Remove(session);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<VenueSessionDto>> GetVenueSessionsAsync(int venueId)
        {
            return await _context.VenueSessions
                .AsNoTracking()
                .Include(s => s.VenueOffering)
                .Include(s => s.TicketTypes)
                .Where(s => s.VenueId == venueId)
                .OrderBy(s => s.StartTime)
                .Select(s => new VenueSessionDto
                {
                    Id = s.Id,
                    VenueId = s.VenueId,
                    VenueOfferingId = s.VenueOfferingId,
                    OfferingName = s.VenueOffering != null ? s.VenueOffering.Name : string.Empty,
                    Name = s.Name,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    DaysOfWeek = s.DaysOfWeek,
                    DefaultCapacity = s.DefaultCapacity,
                    IsActive = s.IsActive,
                    TicketTypes = s.TicketTypes.Select(t => new SessionTicketTypeDto
                    {
                        Id = t.Id,
                        VenueSessionId = t.VenueSessionId,
                        Name = t.Name,
                        Price = t.Price,
                        IsActive = t.IsActive
                    }).ToList()
                })
                .ToListAsync();
        }

        public async Task<List<SessionOccurrenceDto>> CreateSessionOccurrenceAsync(
            int sessionId,
            DateOnly startDate,
            DateOnly endDate)
        {
            var session = await _context.VenueSessions
                .FirstOrDefaultAsync(s => s.Id == sessionId);

            if (session == null)
                throw new InvalidOperationException($"VenueSession with ID {sessionId} not found.");

            if (endDate < startDate)
                throw new ArgumentException("End date cannot be earlier than start date.");

            var operatingHours = await _context.VenueOperatingHours
                .AsNoTracking()
                .Where(h => h.VenueId == session.VenueId)
                .ToDictionaryAsync(h => h.DayOfWeek);

            var createdOccurrences = new List<SessionOccurrence>();
            var skippedByHours = false;
            var currentDate = startDate;

            while (currentDate <= endDate)
            {
                var dayFlag = GetWeekDayFlag(currentDate.DayOfWeek);

                if ((session.DaysOfWeek & dayFlag) == dayFlag)
                {
                    if (operatingHours.Count > 0)
                    {
                        if (!operatingHours.TryGetValue(currentDate.DayOfWeek, out var dayHours) ||
                            dayHours.IsClosed ||
                            (session.EndTime > session.StartTime &&
                             (session.StartTime < dayHours.OpenTime || session.EndTime > dayHours.CloseTime)))
                        {
                            skippedByHours = true;
                            currentDate = currentDate.AddDays(1);
                            continue;
                        }
                    }

                    var startAt = currentDate.ToDateTime(session.StartTime);
                    var endAt = session.EndTime > session.StartTime
                        ? currentDate.ToDateTime(session.EndTime)
                        : currentDate.AddDays(1).ToDateTime(session.EndTime);

                    var exists = await _context.SessionOccurrences.AnyAsync(o =>
                        o.VenueSessionId == sessionId && o.StartAt == startAt);

                    if (!exists)
                    {
                        var occurrence = new SessionOccurrence
                        {
                            VenueId = session.VenueId,
                            VenueSessionId = sessionId,
                            StartAt = startAt,
                            EndAt = endAt,
                            Capacity = session.DefaultCapacity,
                            ReservedCount = 0,
                            Status = SessionOccurrenceStatus.Open,
                            CreatedAt = DateTime.UtcNow,
                            CreatedBy = _currentUser.UserId
                        };

                        await _context.SessionOccurrences.AddAsync(occurrence);
                        createdOccurrences.Add(occurrence);
                    }
                }

                currentDate = currentDate.AddDays(1);
            }

            if (createdOccurrences.Count > 0)
            {
                await _context.SaveChangesAsync();
            }
            else if (skippedByHours)
            {
                throw new InvalidOperationException(
                    "No occurrences were generated because the session times fall outside the venue's configured operating hours or on closed days.");
            }

            return createdOccurrences.Select(o => new SessionOccurrenceDto
            {
                Id = o.Id,
                VenueId = o.VenueId,
                VenueSessionId = o.VenueSessionId,
                VenueOfferingId = session.VenueOfferingId,
                SessionName = session.Name,
                StartAt = o.StartAt,
                EndAt = o.EndAt,
                Capacity = o.Capacity,
                ReservedCount = o.ReservedCount,
                Status = o.Status
            }).ToList();
        }

        public async Task<List<SessionOccurrenceDto>> GetSessionOccurrencesAsync(int venueId, DateOnly date)
        {
            var startOfDay = date.ToDateTime(TimeOnly.MinValue);
            var endOfDay = date.ToDateTime(TimeOnly.MaxValue);

            return await _context.SessionOccurrences
                .AsNoTracking()
                .Include(o => o.VenueSession)
                    .ThenInclude(s => s.TicketTypes)
                .Where(o => o.VenueId == venueId && o.StartAt >= startOfDay && o.StartAt <= endOfDay)
                .OrderBy(o => o.StartAt)
                .Select(o => new SessionOccurrenceDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    VenueSessionId = o.VenueSessionId,
                    VenueOfferingId = o.VenueSession != null ? o.VenueSession.VenueOfferingId : 0,
                    SessionName = o.VenueSession != null ? o.VenueSession.Name : string.Empty,
                    StartAt = o.StartAt,
                    EndAt = o.EndAt,
                    Capacity = o.Capacity,
                    ReservedCount = o.ReservedCount,
                    Status = o.Status,
                    TicketTypes = o.VenueSession != null
                        ? o.VenueSession.TicketTypes.Where(t => t.IsActive).Select(t => new SessionTicketTypeDto
                        {
                            Id = t.Id,
                            VenueSessionId = t.VenueSessionId,
                            Name = t.Name,
                            Price = t.Price,
                            IsActive = t.IsActive
                        }).ToList()
                        : new List<SessionTicketTypeDto>()
                })
                .ToListAsync();
        }

        public async Task<List<SessionOccurrenceDto>> GetUpcomingOccurrencesAsync(int venueId, int daysAhead = 7)
        {
            var now = VenueClock.Now;
            var horizon = now.Date.AddDays(Math.Max(1, daysAhead) + 1);

            return await _context.SessionOccurrences
                .AsNoTracking()
                .Include(o => o.VenueSession)
                    .ThenInclude(s => s.TicketTypes)
                .Where(o =>
                    o.VenueId == venueId &&
                    o.Status == SessionOccurrenceStatus.Open &&
                    o.EndAt > now &&
                    o.StartAt < horizon &&
                    o.VenueSession.IsActive)
                .OrderBy(o => o.StartAt)
                .Select(o => new SessionOccurrenceDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    VenueSessionId = o.VenueSessionId,
                    VenueOfferingId = o.VenueSession.VenueOfferingId,
                    SessionName = o.VenueSession.Name,
                    StartAt = o.StartAt,
                    EndAt = o.EndAt,
                    Capacity = o.Capacity,
                    ReservedCount = o.ReservedCount,
                    Status = o.Status,
                    TicketTypes = o.VenueSession.TicketTypes.Where(t => t.IsActive).Select(t => new SessionTicketTypeDto
                    {
                        Id = t.Id,
                        VenueSessionId = t.VenueSessionId,
                        Name = t.Name,
                        Price = t.Price,
                        IsActive = t.IsActive
                    }).ToList()
                })
                .ToListAsync();
        }

        public async Task<SessionOccurrenceDto?> GetSessionOccurrenceByIdAsync(int occurrenceId)
        {
            return await _context.SessionOccurrences
                .AsNoTracking()
                .Include(o => o.VenueSession)
                    .ThenInclude(s => s.TicketTypes)
                .Where(o => o.Id == occurrenceId)
                .Select(o => new SessionOccurrenceDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    VenueSessionId = o.VenueSessionId,
                    VenueOfferingId = o.VenueSession.VenueOfferingId,
                    SessionName = o.VenueSession.Name,
                    StartAt = o.StartAt,
                    EndAt = o.EndAt,
                    Capacity = o.Capacity,
                    ReservedCount = o.ReservedCount,
                    Status = o.Status,
                    TicketTypes = o.VenueSession.TicketTypes.Where(t => t.IsActive).Select(t => new SessionTicketTypeDto
                    {
                        Id = t.Id,
                        VenueSessionId = t.VenueSessionId,
                        Name = t.Name,
                        Price = t.Price,
                        IsActive = t.IsActive
                    }).ToList()
                })
                .FirstOrDefaultAsync();
        }

        public async Task<SessionTicketTypeDto> AddSessionTicketTypeAsync(CreateSessionTicketTypeDto dto)
        {
            var sessionExists = await _context.VenueSessions.AnyAsync(s => s.Id == dto.VenueSessionId);
            if (!sessionExists)
                throw new InvalidOperationException($"VenueSession with ID {dto.VenueSessionId} not found.");

            var ticketType = new SessionTicketType
            {
                VenueSessionId = dto.VenueSessionId,
                Name = dto.Name.Trim(),
                Price = dto.Price,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.SessionTicketTypes.AddAsync(ticketType);
            await _context.SaveChangesAsync();

            return new SessionTicketTypeDto
            {
                Id = ticketType.Id,
                VenueSessionId = ticketType.VenueSessionId,
                Name = ticketType.Name,
                Price = ticketType.Price,
                IsActive = ticketType.IsActive
            };
        }

        public async Task<SessionTicketTypeDto?> UpdateSessionTicketTypeAsync(int ticketTypeId, UpdateSessionTicketTypeDto dto)
        {
            var ticketType = await _context.SessionTicketTypes
                .FirstOrDefaultAsync(t => t.Id == ticketTypeId);

            if (ticketType == null)
                return null;

            ticketType.Name = dto.Name.Trim();
            ticketType.Price = dto.Price;
            ticketType.IsActive = dto.IsActive;
            ticketType.UpdatedAt = DateTime.UtcNow;
            ticketType.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            return new SessionTicketTypeDto
            {
                Id = ticketType.Id,
                VenueSessionId = ticketType.VenueSessionId,
                Name = ticketType.Name,
                Price = ticketType.Price,
                IsActive = ticketType.IsActive
            };
        }

        public async Task<List<SessionTicketTypeDto>> GetSessionTicketTypesAsync(int sessionId)
        {
            return await _context.SessionTicketTypes
                .AsNoTracking()
                .Where(t => t.VenueSessionId == sessionId)
                .OrderBy(t => t.Price)
                .Select(t => new SessionTicketTypeDto
                {
                    Id = t.Id,
                    VenueSessionId = t.VenueSessionId,
                    Name = t.Name,
                    Price = t.Price,
                    IsActive = t.IsActive
                })
                .ToListAsync();
        }

        private static WeekDays GetWeekDayFlag(DayOfWeek dayOfWeek)
        {
            return dayOfWeek switch
            {
                DayOfWeek.Sunday => WeekDays.Sunday,
                DayOfWeek.Monday => WeekDays.Monday,
                DayOfWeek.Tuesday => WeekDays.Tuesday,
                DayOfWeek.Wednesday => WeekDays.Wednesday,
                DayOfWeek.Thursday => WeekDays.Thursday,
                DayOfWeek.Friday => WeekDays.Friday,
                DayOfWeek.Saturday => WeekDays.Saturday,
                _ => WeekDays.None
            };
        }
    }
}
