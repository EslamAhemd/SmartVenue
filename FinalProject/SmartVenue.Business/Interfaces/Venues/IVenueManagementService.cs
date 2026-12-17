using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueManagementService
    {
        Task<VenueDto> CreateVenueAsync(CreateVenueDto dto);
        Task<VenueDto?> UpdateVenueAsync(int venueId, UpdateVenueDto dto);
        Task<bool> DeleteVenueAsync(int venueId);
        Task<VenueDetailsDto?> GetVenueByIdAsync(int venueId);
        Task<VenueImageDto> AddVenueImageAsync(int venueId, VenueImageDto dto);
        Task<bool> RemoveVenueImageAsync(int imageId);
        Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId);
        Task<VenuePolicyDto> UpdateVenuePolicyAsync(int venueId, VenuePolicyDto dto);

        Task<List<VenueDto>> GetVenuesByOwnerAsync(int ownerId);
        Task<bool> PublishVenueAsync(int venueId, int ownerId);
        Task<VenueDashboardStatsDto> GetVenueDashboardStatsAsync(int venueId);
        Task<bool> UpdateVenueRatingAsync(int venueId, decimal averageRating, int reviewCount);

        Task<VenueOperatingHourDto> AddOperatingHourAsync(int venueId, VenueOperatingHourDto dto);
        Task<VenueOperatingHourDto?> UpdateOperatingHourAsync(int operatingHourId, VenueOperatingHourDto dto);
        Task<List<VenueOperatingHourDto>> GetOperatingHoursAsync(int venueId);

        Task<ExternalBookingLinkDto> AddExternalBookingLinkAsync(int venueId, ExternalBookingLinkDto dto);
        Task<ExternalBookingLinkDto?> UpdateExternalBookingLinkAsync(int linkId, ExternalBookingLinkDto dto);
        Task<bool> VerifyExternalBookingLinkAsync(int linkId, bool isVerified);

        Task<VenuePartnershipDto?> GetVenuePartnershipAsync(int venueId);
        Task<VenuePartnershipDto> SaveVenuePartnershipAsync(int venueId, VenuePartnershipDto dto);
    }
}
