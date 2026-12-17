using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Payments
{
    public class PaymentTransaction : BaseEntity
    {
        public string PaymentCode { get; set; } = string.Empty;

        /// <summary>Null for walk-in customers.</summary>
        public int? CustomerId { get; set; }

        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }

        public int? CustomerSubscriptionId { get; set; }
        public CustomerSubscription? CustomerSubscription { get; set; }

        public decimal Amount { get; set; }
        public string Currency { get; set; } = "EGP";

        public PaymentMethod Method { get; set; }
        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        /// <summary>Reserved for the real gateway in V3.</summary>
        public string? ExternalReference { get; set; }
        public string? GatewayName { get; set; }
        public string? CheckoutUrl { get; set; }
        public string? FailureReason { get; set; }

        public int? ConfirmedByUserId { get; set; }
        public DateTime? PaidAt { get; set; }

        public ICollection<Refund> Refunds { get; set; } = new List<Refund>();

        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}
