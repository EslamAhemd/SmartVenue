using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.DTOs.Booking;

namespace SmartVenue.Business.DTOs.WalkIn
{
    public class CreateWalkInDto
    {
        [Required]
        public int VenueId { get; set; }

        [Required]
        public int VenueOfferingId { get; set; }

        [Required]
        public int SessionOccurrenceId { get; set; }

        [Required]
        [StringLength(150, MinimumLength = 2)]
        public string WalkInName { get; set; } = string.Empty;

        [Phone]
        [StringLength(20)]
        public string? WalkInPhone { get; set; }

        [Required]
        [MinLength(1)]
        public List<CreateBookingItemDto> Items { get; set; } = new();
    }
}