using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class VenueJoinRequestDto
    {
        public int Id { get; set; }
        public int RequesterId { get; set; }
        public string RequesterName { get; set; } = string.Empty;
        public string RequesterEmail { get; set; } = string.Empty;
        public string VenueName { get; set; } = string.Empty;
        public VenueType VenueType { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public int ApproxCapacity { get; set; }
        public string? Description { get; set; }
        public string ContactPhone { get; set; } = string.Empty;
        public string? WebsiteUrl { get; set; }
        public VenueJoinRequestStatus Status { get; set; }
        public int? ReviewedByUserId { get; set; }
        public string? ReviewNote { get; set; }
        public int? CreatedVenueId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }
}
