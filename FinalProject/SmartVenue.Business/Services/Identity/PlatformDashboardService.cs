using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Identity
{
    public sealed class PlatformDashboardService : IPlatformDashboardService
    {
        private readonly IAppDbContext _db;
        private readonly UserManager<ApplicationUser> _users;

        public PlatformDashboardService(IAppDbContext db, UserManager<ApplicationUser> users)
        {
            _db = db;
            _users = users;
        }

        public async Task<PlatformDashboardDto> GetPlatformDashboardAsync(CancellationToken ct = default)
        {
            var byRole = new Dictionary<string, int>();
            foreach (var role in AppRoles.All)
                byRole[role] = (await _users.GetUsersInRoleAsync(role)).Count;

            var openPeople = await _db.Visits
                .Where(v => v.Status == VisitStatus.InProgress)
                .SumAsync(v => (int?)v.PartySize, ct) ?? 0;

            return new PlatformDashboardDto
            {
                TotalUsers = await _users.Users.CountAsync(ct),
                UsersByRole = byRole,
                TotalVenues = await _db.Venues.CountAsync(ct),
                PublishedVenues = await _db.Venues.CountAsync(v => v.Status == VenueStatus.Published, ct),
                PendingJoinRequests = await _db.VenueJoinRequests.CountAsync(r => r.Status == VenueJoinRequestStatus.PendingReview, ct),
                TotalBookings = await _db.Bookings.CountAsync(ct),
                PeopleInsideNow = openPeople,
                GeneratedAtUtc = DateTime.UtcNow
            };
        }
    }

}
