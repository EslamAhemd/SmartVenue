using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class CreateSessionTicketTypeDto
    {
        [Required(ErrorMessage = "Venue session ID is required")]
        public int VenueSessionId { get; set; }

        [Required(ErrorMessage = "Ticket type name is required")]
        [MaxLength(100, ErrorMessage = "Ticket type name cannot exceed 100 characters")]
        public string Name { get; set; } = string.Empty;

        [Range(0, 50000, ErrorMessage = "Price must be between 0 and 50,000")]
        public decimal Price { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
