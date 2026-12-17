using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class UpdateVenueDto
    {
        [Required(ErrorMessage = "Venue name is required")]
        [MaxLength(100, ErrorMessage = "Venue name cannot exceed 100 characters")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000, ErrorMessage = "Description cannot exceed 1000 characters")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Venue type is required")]
        public VenueType VenueType { get; set; }

        [Required(ErrorMessage = "Address is required")]
        [MaxLength(250, ErrorMessage = "Address cannot exceed 250 characters")]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "City is required")]
        [MaxLength(100, ErrorMessage = "City cannot exceed 100 characters")]
        public string City { get; set; } = string.Empty;

        [Range(1, 100000, ErrorMessage = "Total capacity must be at least 1")]
        public int TotalCapacity { get; set; }

        public VenueStatus Status { get; set; }

        public bool IsContracted { get; set; }
    }
}
