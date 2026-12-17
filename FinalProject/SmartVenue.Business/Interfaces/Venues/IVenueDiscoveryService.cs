using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueDiscoveryService
    {
        Task<List<VenueListItemDto>> GetAllVenuesAsync();
        Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchDto searchDto);
        Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchFilterDto filterDto);
        Task<VenueDetailsDto?> GetVenueDetailsAsync(int venueId);
    }
}
