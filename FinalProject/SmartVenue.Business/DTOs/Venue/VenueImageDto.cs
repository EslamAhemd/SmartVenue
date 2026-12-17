using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueImageDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }

        [Required(ErrorMessage = "Image URL is required")]
        [MaxLength(1000, ErrorMessage = "Image URL cannot exceed 1000 characters")]
        public string? Url { get; set; } = string.Empty;

        public bool IsPrimary { get; set; }
        public int SortOrder { get; set; }
    }
}
