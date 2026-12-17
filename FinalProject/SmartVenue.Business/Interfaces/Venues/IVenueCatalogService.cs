using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueCatalogService
    {
        Task<VenueOfferingDto> AddVenueOfferingAsync(CreateVenueOfferingDto dto);
        Task<VenueOfferingDto?> UpdateVenueOfferingAsync(int offeringId, UpdateVenueOfferingDto dto);
        Task<bool> DeleteVenueOfferingAsync(int offeringId);
        Task<List<VenueOfferingDto>> GetVenueOfferingsAsync(int venueId);
        Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId);

        Task<int?> GetVenueOwnerIdAsync(int venueId);
        Task<List<int>> GetOwnedVenueIdsAsync(int ownerId);
    }
}
