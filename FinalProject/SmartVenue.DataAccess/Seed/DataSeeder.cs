using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.Constants;
using SmartVenue.Business.Entities.Administration;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Support;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Seed
{
    public static class DataSeeder
    {
        public const string DemoPassword = "Demo@12345";

        public const string PoolName = "Blue Wave Swimming Pool";
        public const string CinemaName = "Star Cinema";
        public const string ExternalCinemaName = "Grand Cinema City Stars";

        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SmartVenueDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();

            foreach (var role in AppRoles.All)
                if (!await roles.RoleExistsAsync(role))
                    await roles.CreateAsync(new IdentityRole<int>(role));

            var admin = await EnsureUserAsync(users, "admin@smartvenue.local", "Platform Admin", AppRoles.PlatformAdmin);
            var owner = await EnsureUserAsync(users, "owner@smartvenue.local", "Demo Venue Owner", AppRoles.VenueOwner);
            var employee = await EnsureUserAsync(users, "employee@smartvenue.local", "Demo Employee", AppRoles.VenueEmployee);
            await EnsureUserAsync(users, "customer@smartvenue.local", "Demo Customer", AppRoles.Customer);

            // ---- V1 data (only on an empty database) ----
            if (!await db.Venues.AnyAsync())
                await SeedV1Async(db, owner, employee);

            // ---- V2 data (runs once; also works on a database upgraded from V1) ----
            var supervisor = await EnsureUserAsync(users, "supervisor@smartvenue.local", "Demo Supervisor", AppRoles.VenueEmployee);
            await SeedV2Async(db, admin, employee, supervisor);
        }

        // =====================================================================  V1

        private static async Task SeedV1Async(SmartVenueDbContext db, ApplicationUser owner, ApplicationUser employee)
        {
            var pool = BuildVenue(owner.Id, PoolName, VenueType.SwimmingPool,
                "Olympic-size indoor pool with family hours.", "12 Nile Corniche", "Cairo", 60);
            var cinema = BuildVenue(owner.Id, CinemaName, VenueType.Cinema,
                "Single-screen cinema with evening shows.", "5 Tahrir Square", "Cairo", 80);

            var swim = new VenueOffering { Name = "Open Swim", BasePrice = 100, Description = "Access to the main pool." };
            var movie = new VenueOffering { Name = "Movie Night", BasePrice = 120, Description = "One screening." };
            pool.Offerings.Add(swim);
            cinema.Offerings.Add(movie);

            var morning = BuildSession(pool, swim, "Morning Swim", new TimeOnly(9, 0), new TimeOnly(11, 0), 30,
                ("Adult", 100m), ("Child", 50m));
            var evening = BuildSession(pool, swim, "Evening Swim", new TimeOnly(17, 0), new TimeOnly(19, 0), 30,
                ("Adult", 100m), ("Child", 50m));
            var show = BuildSession(cinema, movie, "Night Show", new TimeOnly(20, 0), new TimeOnly(22, 30), 80,
                ("Standard", 120m), ("VIP", 200m));

            db.Venues.AddRange(pool, cinema);
            await db.SaveChangesAsync();

            // Occurrences for the next 7 days (unique per session + StartAt).
            var today = DateTime.UtcNow.Date;
            foreach (var session in new[] { morning, evening, show })
            {
                for (var d = 0; d < 7; d++)
                {
                    var date = today.AddDays(d);
                    var flag = (WeekDays)(1 << (int)date.DayOfWeek);
                    if (!session.DaysOfWeek.HasFlag(flag)) continue;

                    db.SessionOccurrences.Add(new SessionOccurrence
                    {
                        VenueId = session.VenueId,
                        VenueSessionId = session.Id,
                        StartAt = date + session.StartTime.ToTimeSpan(),
                        EndAt = date + session.EndTime.ToTimeSpan(),
                        Capacity = session.DefaultCapacity,
                        Status = SessionOccurrenceStatus.Open
                    });
                }
            }

            db.VenueEmployees.Add(new VenueEmployee { UserId = employee.Id, VenueId = pool.Id, IsActive = true });
            await db.SaveChangesAsync();
        }

        // =====================================================================  V2

        private static async Task SeedV2Async(
            SmartVenueDbContext db, ApplicationUser admin, ApplicationUser employee, ApplicationUser supervisor)
        {
            // "First V2 run" = no platform settings yet. Guards the demo tweaks below so a later run
            // never overwrites values that an admin or owner changed on purpose.
            var firstRun = !await db.PlatformSettings.AnyAsync();

            // ---- platform settings (insert only the missing keys) ----
            var wanted = new (string Key, string Value, string Type, string Description)[]
            {
                (PlatformSettingKeys.CrowdedThresholdPercent, "70", "int",
                    "Occupancy % at/above which a venue is shown as Crowded."),
                (PlatformSettingKeys.FullThresholdPercent, "90", "int",
                    "Occupancy % at/above which a venue is shown as Full."),
                (PlatformSettingKeys.ReviewEditWindowDays, "7", "int",
                    "Days during which a customer can edit their review."),
                (PlatformSettingKeys.DefaultHoldMinutes, "15", "int",
                    "Default minutes a Pending booking holds seats while waiting for payment."),
                (PlatformSettingKeys.DefaultWaitingListOfferMinutes, "10", "int",
                    "Default minutes a waiting-list customer has to accept an offer."),
                (PlatformSettingKeys.DefaultCommissionPercent, "10", "decimal",
                    "Default commission % for new partnerships.")
            };
            var existingKeys = await db.PlatformSettings.Select(s => s.Key).ToListAsync();
            foreach (var w in wanted.Where(w => !existingKeys.Contains(w.Key)))
                db.PlatformSettings.Add(new PlatformSetting
                {
                    Key = w.Key,
                    Value = w.Value,
                    ValueType = w.Type,
                    Description = w.Description,
                    UpdatedAt = DateTime.UtcNow
                });

            var pool = await db.Venues.Include(v => v.Policy).FirstOrDefaultAsync(v => v.Name == PoolName);
            var cinema = await db.Venues.Include(v => v.Policy).FirstOrDefaultAsync(v => v.Name == CinemaName);

            if (firstRun)
            {
                // Pool asks for payment (demo of Hold -> pay -> confirm). Cinema keeps V1 instant confirmation.
                if (pool?.Policy is { } pp) { pp.RequiresPayment = true; pp.HoldMinutes = 15; }
                if (cinema?.Policy is { } cp) { cp.RequiresPayment = false; }

                // Demo employee can scan but cannot adjust occupancy; the supervisor can do both.
                var emp = await db.VenueEmployees.FirstOrDefaultAsync(e => e.UserId == employee.Id);
                if (emp is not null) { emp.CanScanTickets = true; emp.CanAdjustOccupancy = false; }

                if (pool is not null &&
                    !await db.VenueEmployees.AnyAsync(e => e.UserId == supervisor.Id && e.VenueId == pool.Id))
                {
                    db.VenueEmployees.Add(new VenueEmployee
                    {
                        UserId = supervisor.Id,
                        VenueId = pool.Id,
                        IsActive = true,
                        CanScanTickets = true,
                        CanRegisterWalkIn = true,
                        CanAdjustOccupancy = true,
                        CanConfirmCashPayments = true
                    });
                }
            }

            // ---- operating hours (contracted demo venues: open every day, wide enough for the seeded sessions) ----
            if (pool is not null) await EnsureOperatingHoursAsync(db, pool.Id, new TimeOnly(8, 0), new TimeOnly(22, 0), null);
            if (cinema is not null) await EnsureOperatingHoursAsync(db, cinema.Id, new TimeOnly(12, 0), new TimeOnly(23, 59), null);

            // ---- subscription plans ----
            if (firstRun && pool is not null && !await db.SubscriptionPlans.AnyAsync(p => p.VenueId == pool.Id))
            {
                db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan
                    {
                        VenueId = pool.Id,
                        Name = "Monthly Pass",
                        PlanType = SubscriptionPlanType.Monthly,
                        DurationDays = 30,
                        Price = 600m,
                        IsActive = true,
                        Description = "Unlimited entries for 30 days."
                    },
                    new SubscriptionPlan
                    {
                        VenueId = pool.Id,
                        Name = "10-Visit Pack",
                        PlanType = SubscriptionPlanType.VisitPack,
                        TotalUses = 10,
                        DurationDays = 90,
                        Price = 800m,
                        IsActive = true,
                        Description = "Ten entries, valid for 90 days."
                    });
            }
            if (firstRun && cinema is not null && !await db.SubscriptionPlans.AnyAsync(p => p.VenueId == cinema.Id))
            {
                db.SubscriptionPlans.Add(new SubscriptionPlan
                {
                    VenueId = cinema.Id,
                    Name = "5-Movie Pack",
                    PlanType = SubscriptionPlanType.VisitPack,
                    TotalUses = 5,
                    DurationDays = 60,
                    Price = 500m,
                    IsActive = true,
                    Description = "Five screenings, valid for 60 days."
                });
            }

            // ---- non-contracted venue with a verified external booking link ----
            if (!await db.Venues.AnyAsync(v => v.Name == ExternalCinemaName))
            {
                var external = new Venue
                {
                    OwnerId = null,                      // no owner on the platform
                    Name = ExternalCinemaName,
                    VenueType = VenueType.Cinema,
                    Description = "Large multiplex. Booking is done on the venue's own website.",
                    Address = "Omar Ibn El-Khattab St, Nasr City",
                    City = "Cairo",
                    ContactPhone = "+20 100 000 0000",     // demo value
                    WebsiteUrl = "https://example.com/grand-cinema",
                    TotalCapacity = 600,
                    Status = VenueStatus.Published,
                    IsContracted = false,
                    Policy = new VenuePolicy { CancellationCutoffMinutes = 60, MaxPartySize = 10, AllowReviews = true },
                    Partnership = new VenuePartnership
                    {
                        Status = PartnershipStatus.Prospect,
                        CommissionPercent = 10m,
                        ManagedByUserId = admin.Id,
                        Notes = "Demo non-contracted venue."
                    },
                    ExternalBookingLinks =
                    {
                        new VenueExternalBookingLink
                        {
                            Url = "https://example.com/grand-cinema/book",
                            Label = "Book on the cinema website",
                            IsVerified = true,
                            VerifiedByUserId = admin.Id,
                            VerifiedAt = DateTime.UtcNow,
                            IsActive = true
                        }
                    }
                };
                db.Venues.Add(external);
                await db.SaveChangesAsync();

                // Closed on Mondays to demonstrate IsClosed.
                await EnsureOperatingHoursAsync(db, external.Id, new TimeOnly(11, 0), new TimeOnly(23, 59), DayOfWeek.Monday);
            }

            // ---- "contact us" channels (placeholder numbers) ----
            if (!await db.SupportContactChannels.AnyAsync())
            {
                db.SupportContactChannels.Add(new SupportContactChannel
                {
                    VenueId = null,
                    ChannelType = ContactChannelType.WhatsApp,
                    Url = "https://wa.me/200000000000",
                    Purpose = "SmartVenue platform support",
                    IsActive = true
                });
                if (pool is not null)
                    db.SupportContactChannels.Add(new SupportContactChannel
                    {
                        VenueId = pool.Id,
                        ChannelType = ContactChannelType.WhatsApp,
                        Url = "https://wa.me/200000000001",
                        Purpose = "Blue Wave front desk",
                        IsActive = true
                    });
            }

            await db.SaveChangesAsync();
        }

        private static async Task EnsureOperatingHoursAsync(
            SmartVenueDbContext db, int venueId, TimeOnly open, TimeOnly close, DayOfWeek? closedDay)
        {
            var existing = await db.VenueOperatingHours
                .Where(h => h.VenueId == venueId).Select(h => h.DayOfWeek).ToListAsync();

            foreach (var day in Enum.GetValues<DayOfWeek>().Where(d => !existing.Contains(d)))
            {
                var isClosed = closedDay.HasValue && day == closedDay.Value;
                db.VenueOperatingHours.Add(new VenueOperatingHour
                {
                    VenueId = venueId,
                    DayOfWeek = day,
                    OpenTime = open,
                    CloseTime = close,
                    IsClosed = isClosed
                });
            }
            await db.SaveChangesAsync();
        }

        // =====================================================================  helpers

        private static Venue BuildVenue(int ownerId, string name, VenueType type,
            string description, string address, string city, int capacity) => new()
            {
                OwnerId = ownerId,
                Name = name,
                VenueType = type,
                Description = description,
                Address = address,
                City = city,
                TotalCapacity = capacity,
                Status = VenueStatus.Published,
                IsContracted = true,
                Policy = new VenuePolicy { CancellationCutoffMinutes = 60, MaxPartySize = 10 }
            };

        private static VenueSession BuildSession(Venue venue, VenueOffering offering, string name,
            TimeOnly start, TimeOnly end, int capacity, params (string Name, decimal Price)[] tickets)
        {
            var session = new VenueSession
            {
                Name = name,
                VenueOffering = offering,
                StartTime = start,
                EndTime = end,
                DaysOfWeek = WeekDays.All,
                DefaultCapacity = capacity,
                IsActive = true
            };
            foreach (var t in tickets)
                session.TicketTypes.Add(new SessionTicketType { Name = t.Name, Price = t.Price });

            venue.Sessions.Add(session);
            return session;
        }

        private static async Task<ApplicationUser> EnsureUserAsync(
            UserManager<ApplicationUser> users, string email, string fullName, string role)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = fullName,
                    IsActive = true
                };
                var created = await users.CreateAsync(user, DemoPassword);
                if (!created.Succeeded)
                    throw new InvalidOperationException(
                        $"Seeding {email} failed: {string.Join("; ", created.Errors.Select(e => e.Description))}");
            }

            if (!await users.IsInRoleAsync(user, role))
                await users.AddToRoleAsync(user, role);

            return user;
        }
    }
}
