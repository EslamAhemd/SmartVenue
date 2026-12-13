using System;
using System.Collections.Generic;
using System.Text;

using SmartVenue.Business.DTOs.Occupancy;

namespace SmartVenue.Business.Interfaces.Occupancy
{
    public interface IOccupancyService
    {
        Task<OccupancyStatusDto> GetOccupancyStatusAsync(
            int venueId,
            CancellationToken ct = default);

        Task<IReadOnlyList<PeakHourDto>> GetPeakHoursAsync(
            int venueId,
            DateTime from,
            DateTime to,
            CancellationToken ct = default);
    }
}
