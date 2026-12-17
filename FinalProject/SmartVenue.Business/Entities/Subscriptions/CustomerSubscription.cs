using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Subscriptions
{
    public class CustomerSubscription : BaseEntity
    {
        public int PlanId { get; set; }
        public SubscriptionPlan Plan { get; set; } = null!;

        public int CustomerId { get; set; }
        public ApplicationUser Customer { get; set; } = null!;

        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public SubscriptionStatus Status { get; set; } = SubscriptionStatus.PendingPayment;

        // Null while PendingPayment; set when payment is confirmed.
        public DateTime? StartsAt { get; set; }
        public DateTime? ExpiresAt { get; set; }

        /// <summary>Null for Monthly plans.</summary>
        public int? RemainingUses { get; set; }

        /// <summary>Snapshot of the plan price at purchase time.</summary>
        public decimal PricePaid { get; set; }

        public DateTime? CancelledAt { get; set; }

        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public QrTicket? QrTicket { get; set; }
        public ICollection<Visit> Visits { get; set; } = new List<Visit>();
        public ICollection<PaymentTransaction> Payments { get; set; } = new List<PaymentTransaction>();
    }
}
