using Microsoft.Extensions.DependencyInjection;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public static class VenueServiceExtensions
    {
        public static IServiceCollection AddVenueServices(this IServiceCollection services)
        {
            services.AddScoped<IVenueManagementService, VenueManagementService>();
            services.AddScoped<IVenueCatalogService, VenueCatalogService>();
            services.AddScoped<IVenueSessionService, VenueSessionService>();
            services.AddScoped<IVenueDiscoveryService, VenueDiscoveryService>();
            return services;
        }
    }
}
