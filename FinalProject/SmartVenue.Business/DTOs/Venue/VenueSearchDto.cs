using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueSearchDto
    {
        public string? SearchTerm { get; set; }
        public string? City { get; set; }
        public VenueType? VenueType { get; set; }
        public decimal? MaxPrice { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 12;
    }
}
