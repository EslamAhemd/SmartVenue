using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class ExternalBookingLinkDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }

        [Required(ErrorMessage = "Booking URL is required")]
        [Url(ErrorMessage = "Please enter a valid URL (starting with http:// or https://)")]
        [MaxLength(500, ErrorMessage = "URL cannot exceed 500 characters")]
        public string Url { get; set; } = string.Empty;

        [MaxLength(100, ErrorMessage = "Label cannot exceed 100 characters")]
        public string? Label { get; set; }

        public bool IsVerified { get; set; }
        public int? VerifiedByUserId { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
