using System;
using System.Collections.Generic;
using System.Text;

using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Occupancy
{
    public class OccupancyStatusDto
    {
        public int VenueId { get; set; }

        public int CurrentOccupancy { get; set; }

        public int TotalCapacity { get; set; }

        public double OccupancyPercentage { get; set; }

        public OccupancyStatus Status { get; set; }
    }
}
