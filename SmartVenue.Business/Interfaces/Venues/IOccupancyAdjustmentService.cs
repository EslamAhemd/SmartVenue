using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.DTOs.Occupancy;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IOccupancyAdjustmentService
    {
        Task AdjustOccupancyAsync(AdjustOccupancyDto dto);
    }
}
