using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class ReviewRatingSummaryDto
    {
        public int VenueId { get; set; }
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public Dictionary<int, int> StarCounts { get; set; } = new();
    }
}
