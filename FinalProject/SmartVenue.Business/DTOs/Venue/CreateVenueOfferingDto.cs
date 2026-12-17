using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class CreateVenueOfferingDto
    {
        [Required(ErrorMessage = "Venue ID is required")]
        public int VenueId { get; set; }

        [Required(ErrorMessage = "Offering name is required")]
        [MaxLength(100, ErrorMessage = "Offering name cannot exceed 100 characters")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
        public string? Description { get; set; }

        [Range(0, 100000, ErrorMessage = "Base price must be between 0 and 100,000")]
        public decimal BasePrice { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
