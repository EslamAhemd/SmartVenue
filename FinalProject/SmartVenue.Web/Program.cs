
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Services.Payments;
using SmartVenue.Business.Interfaces.Subscriptions;
using SmartVenue.Business.Services.Subscriptions;

using SmartVenue.Business.Constants;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Identity;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Support;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Business.Interfaces.WaitingList;
using SmartVenue.Business.Services.Administration;
using SmartVenue.Business.Services.Booking;
using SmartVenue.Business.Interfaces.Occupancy;



using SmartVenue.Business.Services.Identity;
using SmartVenue.Business.Services.Notifications;
using SmartVenue.Business.Services.Support;
using SmartVenue.Business.Services.Reviews;
using SmartVenue.Business.Services.QrTickets;
using SmartVenue.Business.Common;
using SmartVenue.Business.Services.Venues;
using SmartVenue.Business.Services.Visits;

using SmartVenue.Business.Services.WaitingList;
using SmartVenue.DataAccess.Context;
using SmartVenue.DataAccess.Seed;
using SmartVenue.DataAccess.Email;
using SmartVenue.Web.Extensions;
using SmartVenue.Web.Services;
using SmartVenue.Web.Services.Payments;
using SmartVenue.Web.Services.Background; // V3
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

            // ---- Email ----
            builder.Services.Configure<EmailSettings>(
                builder.Configuration.GetSection("Email"));


            // ---- App services ----
            builder.Services.AddHttpContextAccessor();

            builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
            builder.Services.AddScoped<IIdentityService, IdentityService>();

            builder.Services.AddScoped<IVenueOnboardingService, VenueOnboardingService>();
            builder.Services.AddVenueServices();
            builder.Services.AddScoped<IPlatformDashboardService, PlatformDashboardService>();
            builder.Services.AddScoped<IVenueEmployeeService, VenueEmployeeService>();
            builder.Services.AddScoped<IWalkInService, WalkInService>();

            // Modules that call each other (Booking <-> WaitingList, Venues <-> Booking/Payments/Access)
            // inject Lazy<IService>; this registration resolves it from the container on first use.
            builder.Services.AddTransient(typeof(Lazy<>), typeof(LazyServiceResolver<>));

            builder.Services.AddScoped<IOccupancyNotifier, OccupancyNotifier>();

            // ---- Administration (V2 / Member 5) ----
            builder.Services.AddScoped<IAuditService, AuditService>();
            builder.Services.AddScoped<IUserManagementService, UserManagementService>();
            builder.Services.AddScoped<IPlatformAdminService, PlatformAdminService>();
            builder.Services.AddScoped<IPlatformSettingsReader, PlatformSettingsReader>();

            // ---- Notifications ----
            builder.Services.AddScoped<INotificationService, NotificationService>();
            // ---- Email  ----
            builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
            // ---- Support ----
            builder.Services.AddScoped<ISupportService, SupportService>();
            // ---- Reviews ----
            builder.Services.AddScoped<IReviewService, ReviewService>();
            // ---- Waiting List ----
            builder.Services.AddScoped<IWaitingListService, WaitingListService>();

            // ---- Booking ----
            builder.Services.AddScoped<IBookingService, BookingService>();
            // ---- Payments ----
            builder.Services.AddScoped<IPaymentService, PaymentService>();
            builder.Services.Configure<PaymobOptions>(builder.Configuration.GetSection("Paymob"));
            builder.Services.AddHttpClient<IPaymentGateway, PaymobGateway>(client =>
            {
                client.BaseAddress = new Uri(builder.Configuration["Paymob:BaseUrl"] ?? "https://accept.paymob.com/", UriKind.Absolute);
            });
            // ---- Subscriptions ----
            builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
            // ---- QR Tickets ----
            builder.Services.AddScoped<IQrTicketService, QrTicketService>();

            // ---- Visits ----
            builder.Services.AddScoped<IVisitService, VisitService>();
            // ---- Occupancy (sum of open visits + manual adjustment) ----
            builder.Services.AddScoped<IOccupancyService, OccupancyService>();

            // ---- Background workers ----
            builder.Services.AddHostedService<EmailDispatchWorker>();
            builder.Services.AddHostedService<MaintenanceWorker>();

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
            builder.Services.AddSmartVenueHardening();

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseSecurityHeaders();
            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapHealthChecks("/health");
            app.MapHub<OccupancyHub>("/hubs/occupancy");

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            // Migrations: automatic only when asked (docker-compose / local dev).
            // In production run them as a separate step: see README.md.
            if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            {
                using var migrationScope = app.Services.CreateScope();
                var context = migrationScope.ServiceProvider
                    .GetRequiredService<SmartVenue.DataAccess.Context.SmartVenueDbContext>();
                await context.Database.MigrateAsync();
            }

            // ---- Development Seed ----
            if (app.Environment.IsDevelopment())
            {
                await DataSeeder.SeedAsync(app.Services);
            }

            app.Run();
        }
    }
}
