
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.Constants;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Identity;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Interfaces.Occupancy;



using SmartVenue.Business.Services.Identity;
using SmartVenue.Business.Services.Administration;
using SmartVenue.Business.Services.Venues;
using SmartVenue.Business.Services.Ticketing;
using SmartVenue.Business.Services.Notifications;
using SmartVenue.Business.Services.Booking;
using SmartVenue.Business.Services.Visits;
using SmartVenue.Business.Services.Subscriptions;
using SmartVenue.Business.Services.Occupancy;

using SmartVenue.DataAccess.Context;
using SmartVenue.DataAccess.Seed;
using SmartVenue.Web.Extensions;
using SmartVenue.Web.Services;
using SmartVenue.Web.Hubs;

namespace SmartVenue.Web
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // ---- Data ----
            builder.Services.AddDbContext<SmartVenueDbContext>(options =>
                options.UseSqlServer(
                    builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddScoped<IAppDbContext>(
                sp => sp.GetRequiredService<SmartVenueDbContext>());

            // ---- Identity ----
            builder.Services
                .AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.Password.RequiredLength = 8;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
                })
                .AddEntityFrameworkStores<SmartVenueDbContext>()
                .AddDefaultTokenProviders();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Auth/Login";
                options.LogoutPath = "/Auth/Logout";
                options.AccessDeniedPath = "/Auth/AccessDenied";
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromDays(7);
            });

            // ---- App services ----
            builder.Services.AddHttpContextAccessor();

            builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
            builder.Services.AddScoped<IIdentityService, IdentityService>();

            builder.Services.AddScoped<IVenueOnboardingService, VenueOnboardingService>();
            builder.Services.AddVenueServices();
            builder.Services.AddScoped<IPlatformDashboardService, PlatformDashboardService>();
            builder.Services.AddScoped<IVenueEmployeeService, VenueEmployeeService>();

            builder.Services.AddScoped<IWalkInService, WalkInService>();

            builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();

            builder.Services.AddScoped<IOccupancyService, OccupancyService>();
            builder.Services.AddScoped<IOccupancyNotifier, OccupancyNotifier>();

            // ---- Administration (V2 / Member 5) ----
            builder.Services.AddScoped<IAuditService, AuditService>();
            builder.Services.AddScoped<IUserManagementService, UserManagementService>();
            builder.Services.AddScoped<IPlatformAdminService, PlatformAdminService>();

            builder.Services.AddScoped<INotificationService, NotificationService>();

            // ---- Booking ----
            builder.Services.AddScoped<IBookingService, BookingService>();

            // ---- QR Tickets ----
            builder.Services.AddScoped<IQrTicketService, QrTicketService>();

            // ---- Visits ----
            builder.Services.AddScoped<IVisitService, VisitService>();
            // ---- Occupancy Adjustments ----
            builder.Services.AddScoped<IOccupancyAdjustmentService, OccupancyAdjustmentService>();

            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(Policies.Admin, p => p.RequireRole(AppRoles.PlatformAdmin));
                options.AddPolicy(Policies.VenueOwner, p => p.RequireRole(AppRoles.VenueOwner));
                options.AddPolicy(Policies.VenueEmployee, p => p.RequireRole(AppRoles.VenueEmployee));
                options.AddPolicy(Policies.VenueStaff, p => p.RequireRole(AppRoles.VenueOwner, AppRoles.VenueEmployee));
                options.AddPolicy(Policies.Customer, p => p.RequireRole(AppRoles.Customer));
            });

            builder.Services.AddControllersWithViews();

            builder.Services.AddSignalR();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapHub<OccupancyHub>("/hubs/occupancy");

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            // ---- Development Seed ----
            if (app.Environment.IsDevelopment())
            {
                await DataSeeder.SeedAsync(app.Services);
            }

            app.Run();
        }
    }
}
