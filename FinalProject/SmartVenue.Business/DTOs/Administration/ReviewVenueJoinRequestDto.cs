using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class ReviewVenueJoinRequestDto
    {
        [Required]
        public VenueJoinRequestStatus Status { get; set; }

        [MaxLength(1000)]
        public string? Note { get; set; }
    }
}
