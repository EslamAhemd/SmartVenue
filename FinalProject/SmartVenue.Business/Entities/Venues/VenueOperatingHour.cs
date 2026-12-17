using SmartVenue.Business.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Venues
{
    public class VenueOperatingHour : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public DayOfWeek DayOfWeek { get; set; }
        public TimeOnly OpenTime { get; set; }
        public TimeOnly CloseTime { get; set; }
        public bool IsClosed { get; set; }
    }
}
