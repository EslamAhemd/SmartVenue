using Microsoft.AspNetCore.Identity;
using SmartVenue.Business.Constants;

namespace SmartVenue.Web.Extensions
{
    public static class Policies
    {
        public const string Admin = "RequireAdmin";
        public const string VenueOwner = "RequireVenueOwner";
        public const string VenueEmployee = "RequireVenueEmployee";
        /// <summary>Owner OR employee (venue-scoped checks are done in the owning module).</summary>
        public const string VenueStaff = "RequireVenueStaff";
        public const string Customer = "RequireCustomer";
    }

    public static class AuthExtensions
    {
        /// <summary>
        /// Cookie settings + authorization policies.
        /// Assumes AddIdentity&lt;ApplicationUser, IdentityRole&gt;().AddEntityFrameworkStores&lt;SmartVenueDbContext&gt;()
        /// is already called in Infrastructure's AddInfrastructure.
        /// </summary>
        public static IServiceCollection AddAppAuthentication(this IServiceCollection services)
        {
            services.Configure<IdentityOptions>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = true;

                o.User.RequireUniqueEmail = true;

                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            });

            services.ConfigureApplicationCookie(o =>
            {
                o.Cookie.Name = ".SmartVenue.Auth";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Always in production
                o.ExpireTimeSpan = TimeSpan.FromHours(8);
                o.SlidingExpiration = true;

                o.LoginPath = "/Account/Login";
                o.AccessDeniedPath = "/Account/AccessDenied";

                // API calls get 401/403 instead of an HTML redirect.
                o.Events.OnRedirectToLogin = ctx =>
                {
                    if (IsApi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    else ctx.Response.Redirect(ctx.RedirectUri);
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    if (IsApi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    else ctx.Response.Redirect(ctx.RedirectUri);
                    return Task.CompletedTask;
                };
            });

            services.AddAuthorization(o =>
            {
                o.AddPolicy(Policies.Admin, p => p.RequireRole(AppRoles.PlatformAdmin));
                o.AddPolicy(Policies.VenueOwner, p => p.RequireRole(AppRoles.VenueOwner));
                o.AddPolicy(Policies.VenueEmployee, p => p.RequireRole(AppRoles.VenueEmployee));
                o.AddPolicy(Policies.VenueStaff, p => p.RequireRole(AppRoles.VenueOwner, AppRoles.VenueEmployee));
                o.AddPolicy(Policies.Customer, p => p.RequireRole(AppRoles.Customer));
            });

            return services;
        }

        private static bool IsApi(HttpRequest r) => r.Path.StartsWithSegments("/api");
    }

}
