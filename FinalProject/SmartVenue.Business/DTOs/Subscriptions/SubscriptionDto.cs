
using System;

namespace SmartVenue.Business.DTOs.Subscriptions
{
    public class SubscriptionDto
    {
        public int Id { get; set; }

        public int PlanId { get; set; }

        public string PlanName { get; set; } = string.Empty;

        public int VenueId { get; set; }

        public string VenueName { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public DateTime? StartsAt { get; set; }

        public DateTime? ExpiresAt { get; set; }

        public int? RemainingUses { get; set; }

        public decimal PricePaid { get; set; }

        public int? QrTicketId { get; set; }
    }
}
