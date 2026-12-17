using System.Collections.Generic;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueDetailsDto
    {
        public int Id { get; set; }
        public int? OwnerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public VenueType VenueType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public int TotalCapacity { get; set; }
        public VenueStatus Status { get; set; }
        public bool IsContracted { get; set; }
        public PartnershipStatus? PartnershipStatus { get; set; }
        public string? ContactPhone { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public double Rating { get; set; } = 4.8;
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public int InsideNow { get; set; }
        public int CurrentOccupancy { get; set; }
        public bool ShowPublicOccupancy { get; set; } = true;
        public bool CanViewExactOccupancy { get; set; } = true;
        public string? OccupancyStatus { get; set; }
        public string CrowdingStatus => CrowdStatus;
        public int CrowdedThresholdPct { get; set; } = 70;
        public int FullThresholdPct { get; set; } = 90;
        /// <summary>Available | Crowded | Full.</summary>
        public string CrowdStatus => !string.IsNullOrWhiteSpace(OccupancyStatus)
            ? OccupancyStatus
            : OccupancyPercentage >= FullThresholdPct ? "Full"
            : OccupancyPercentage >= CrowdedThresholdPct ? "Crowded" : "Available";
        public int OccupancyPercentage => TotalCapacity > 0 ? (int)System.Math.Round((double)InsideNow / TotalCapacity * 100) : 0;

        public VenuePolicyDto? Policy { get; set; }
        public VenuePartnershipDto? Partnership { get; set; }
        public List<VenueImageDto> Images { get; set; } = new();
        public List<VenueOfferingDto> Offerings { get; set; } = new();
        public List<VenueSessionDto> Sessions { get; set; } = new();
        public List<VenueOperatingHourDto> OperatingHours { get; set; } = new();
        public List<ExternalBookingLinkDto> ExternalBookingLinks { get; set; } = new();
    }
}
