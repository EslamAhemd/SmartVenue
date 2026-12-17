using System;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueDto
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
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public string? ContactPhone { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
