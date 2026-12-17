using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class ReviewDto
    {
        public int Id { get; set; }

        public int VenueId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;

        public int Rating { get; set; }
        public string? Comment { get; set; }

        public string Status { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
