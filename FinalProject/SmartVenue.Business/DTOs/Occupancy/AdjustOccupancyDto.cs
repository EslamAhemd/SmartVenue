using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Occupancy
{
    public class AdjustOccupancyDto
    {
        [Required]
        public int VenueId { get; set; }

        [Required]
        public int VisitId { get; set; }

        [Required]
        [StringLength(500, MinimumLength = 3)]
        public string Reason { get; set; } = string.Empty;
    }
}
