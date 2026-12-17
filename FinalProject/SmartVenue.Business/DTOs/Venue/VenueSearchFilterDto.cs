using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueSearchFilterDto
    {
        public string? SearchTerm { get; set; }
        public string? City { get; set; }
        public VenueType? VenueType { get; set; }
        public decimal? MinRating { get; set; }
        public string? CrowdLevel { get; set; }
        public bool? IsContracted { get; set; }
        public PartnershipStatus? PartnershipStatus { get; set; }
        public decimal? MaxPrice { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 12;
    }
}
