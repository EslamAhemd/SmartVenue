using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class PlatformVenueFilterDto
    {
        public string? Search { get; set; }
        public string? City { get; set; }
        public VenueStatus? Status { get; set; }
        public bool? IsContracted { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class PlatformVenueListItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public VenueType VenueType { get; set; }
        public VenueStatus Status { get; set; }
        public bool IsContracted { get; set; }
        public int? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public int TotalCapacity { get; set; }
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public PartnershipStatus? PartnershipStatus { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
