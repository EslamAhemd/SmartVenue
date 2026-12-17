using SmartVenue.Business.DTOs.Occupancy;

namespace SmartVenue.Business.Interfaces.Visits
{
    /// <summary>
    /// Occupancy = sum of PartySize of the OPEN visits of the venue. It is never a counter that is edited.
    /// Replaces the old IOccupancyAdjustmentService (that name is not in the reference).
    /// </summary>
    public interface IOccupancyService
    {
        /// <summary>Venues -> Access contract. No authorization: the caller decides what may be shown.</summary>
        Task<int> GetCurrentOccupancyAsync(int venueId);

        /// <summary>One query for many venues (crowd filter in discovery).</summary>
        Task<Dictionary<int, int>> GetOccupancyForVenuesAsync(IReadOnlyCollection<int> venueIds);

        /// <summary>V3 Venues -> Occupancy status contract ("Available" / "Crowded" / "Full") using PlatformSetting thresholds.</summary>
        Task<string> GetOccupancyStatusAsync(int venueId);

        /// <summary>V3 batch occupancy status lookup for many venues ("Available" / "Crowded" / "Full").</summary>
        Task<Dictionary<int, string>> GetOccupancyStatusesAsync(IReadOnlyCollection<int> venueIds);

        Task<IReadOnlyList<OccupancyHistoryDto>> GetOccupancyHistoryAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null,
            int take = 100);

        /// <summary>Manual adjustment: closes an open Visit with a mandatory reason (OccupancyAdjustment + AuditLog).</summary>
        Task AdjustOccupancyAsync(AdjustOccupancyDto dto);

        Task<IReadOnlyList<PeakHourDto>> GetPeakHoursAsync(int venueId, DateTime from, DateTime to);
    }
}
