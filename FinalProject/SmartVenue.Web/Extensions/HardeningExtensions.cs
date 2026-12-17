using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SmartVenue.Business.Interfaces;

namespace SmartVenue.Web.Extensions
{
    public static class HardeningExtensions
    {
        // POSTs that are worth brute forcing: login, gate scanning, booking.
        private static readonly string[] Sensitive = { "/auth", "/account", "/checkin", "/qr", "/booking" };

        public static IServiceCollection AddSmartVenueHardening(this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    var path = context.Request.Path.Value ?? string.Empty;
                    var area = Sensitive.FirstOrDefault(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));
                    if (!HttpMethods.IsPost(context.Request.Method) || area is null)
                        return RateLimitPartition.GetNoLimiter("open");

                    var who = context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter($"{area}:{who}", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = area is "/checkin" or "/qr" ? 60 : 10,
                        Window = TimeSpan.FromMinutes(1)
                    });
                });
            });

            services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
            return services;
        }

        public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
            => app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
                context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                await next();
            });
    }

    public sealed class DatabaseHealthCheck : IHealthCheck
    {
        private readonly IAppDbContext _db;
        public DatabaseHealthCheck(IAppDbContext db) => _db = db;

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            try
            {
                await _db.Venues.AnyAsync(ct);
                return HealthCheckResult.Healthy();
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Database is not reachable.", ex);
            }
        }
    }
}
