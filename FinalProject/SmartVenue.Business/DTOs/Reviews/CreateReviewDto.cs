using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class CreateReviewDto
    {
        public int VenueId { get; set; }
        public int VisitId { get; set; }

        public int Rating { get; set; }
        public string? Comment { get; set; }
    }
}
