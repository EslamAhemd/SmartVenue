using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class UpdateReviewDto
    {
        public int ReviewId { get; set; }

        public int Rating { get; set; }
        public string? Comment { get; set; }
    }
}
