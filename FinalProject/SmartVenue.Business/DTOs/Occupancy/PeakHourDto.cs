using System;
using System.Collections.Generic;
using System.Text;


namespace SmartVenue.Business.DTOs.Occupancy
{
    public class PeakHourDto
    {
        public int Hour { get; set; }

        public int DayOfWeek { get; set; }

        public string DayName { get; set; } = string.Empty;

        public int VisitCount { get; set; }
    }
}
