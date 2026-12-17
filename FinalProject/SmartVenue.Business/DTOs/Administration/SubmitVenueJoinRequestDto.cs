using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class SubmitVenueJoinRequestDto
    {
        [Required, MaxLength(100), Display(Name = "Venue name")]
        public string VenueName { get; set; } = string.Empty;

        [Required, Display(Name = "Venue type")]
        public VenueType VenueType { get; set; }

        [Required, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [Range(1, 100000), Display(Name = "Approx. capacity")]
        public int ApproxCapacity { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        [Required, Phone, MaxLength(30), Display(Name = "Contact phone")]
        public string ContactPhone { get; set; } = string.Empty;

        [Url, MaxLength(500), Display(Name = "Website")]
        public string? WebsiteUrl { get; set; }
    }
}
