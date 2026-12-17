using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueListItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public VenueType VenueType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public int TotalCapacity { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public decimal MinPrice { get; set; }
        public int InsideNow { get; set; }
        public double Rating { get; set; } = 4.8;
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public bool IsContracted { get; set; } = true;
        public PartnershipStatus? PartnershipStatus { get; set; }
        public bool ShowPublicOccupancy { get; set; } = true;
        public bool CanViewExactOccupancy { get; set; } = true;
        public string OccupancyStatus { get; set; } = "Available";
        public string CrowdingStatus => OccupancyStatus;
        public int CurrentOccupancy { get; set; }
        public int CrowdModerateThresholdPct { get; set; } = 50;
        public int CrowdBusyThresholdPct { get; set; } = 80;
        public string? PrimaryExternalBookingUrl { get; set; }
        public string? PrimaryExternalBookingLabel { get; set; }
        public int OccupancyPercentage => TotalCapacity > 0 ? (int)Math.Round((double)InsideNow / TotalCapacity * 100) : 0;
    }
}
