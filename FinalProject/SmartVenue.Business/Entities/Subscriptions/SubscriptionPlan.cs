using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Subscriptions
{
    public class SubscriptionPlan : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int? VenueOfferingId { get; set; }
        public VenueOffering? VenueOffering { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public SubscriptionPlanType PlanType { get; set; }

        /// <summary>Required for Monthly. Optional validity window for VisitPack.</summary>
        public int? DurationDays { get; set; }

        /// <summary>Required for VisitPack.</summary>
        public int? TotalUses { get; set; }

        public decimal Price { get; set; }
        public bool IsActive { get; set; } = true;

        public ICollection<CustomerSubscription> Subscriptions { get; set; } = new List<CustomerSubscription>();
    }
}
