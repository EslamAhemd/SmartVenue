using SmartVenue.Business.DTOs.Ticketing;

namespace SmartVenue.Business.Interfaces.Visits
{
    public interface IVisitService
    {
        Task<VisitDto> CheckInAsync(CheckInDto dto);

        Task<VisitDto> CheckOutAsync(CheckOutDto dto);

        Task<VisitDto?> GetVisitByIdAsync(int visitId);

        Task<IReadOnlyList<VisitDto>> GetActiveVisitsByVenueAsync(int venueId);

        /// <summary>V1 reference name: all visits of a venue, newest first, optional date range.</summary>
        Task<IReadOnlyList<VisitDto>> GetVenueVisitsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null);

        /// <summary>Staff only. Public number = IOccupancyService.GetCurrentOccupancyAsync.</summary>
        Task<int> GetCurrentOccupancyAsync(int venueId);

        Task<int> GetVenueCapacityAsync(int venueId);

        /// <summary>Reviews -> Access contract: is this a Completed visit of this customer at this venue.</summary>
        Task<bool> HasCompletedVisitAsync(int customerId, int venueId, int visitId);

        /// <summary>Owner dashboard numbers (Member 3's part of GetOwnerDashboardAsync).</summary>
        Task<VisitStatsDto> GetVisitStatsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null);
    }
}
