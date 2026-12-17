using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Venues
{
    public class Venue : BaseEntity
    {
        // V2: nullable. A non-contracted venue has no owner on the platform (added by the admin).
        public int? OwnerId { get; set; }
        public ApplicationUser? Owner { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public VenueType VenueType { get; set; }

        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;

        // V2
        public string? ContactPhone { get; set; }
        public string? WebsiteUrl { get; set; }

        public int TotalCapacity { get; set; }

        public VenueStatus Status { get; set; } = VenueStatus.Draft;

        public bool IsContracted { get; set; } = true;

        // V2: written ONLY through IVenueManagementService.UpdateVenueRatingAsync (called by ReviewService).
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }

        public VenuePolicy? Policy { get; set; }

        public ICollection<VenueImage> Images { get; set; }
            = new List<VenueImage>();

        public ICollection<VenueOffering> Offerings { get; set; }
            = new List<VenueOffering>();

        public ICollection<VenueSession> Sessions { get; set; }
            = new List<VenueSession>();

        public ICollection<SessionOccurrence> Occurrences { get; set; }
            = new List<SessionOccurrence>();

        public ICollection<VenueEmployee> Employees { get; set; }
            = new List<VenueEmployee>();

        public ICollection<Booking> Bookings { get; set; }
            = new List<Booking>();

        public ICollection<Visit> Visits { get; set; }
            = new List<Visit>();

        public ICollection<OccupancyRecord> OccupancyRecords { get; set; }
            = new List<OccupancyRecord>();

        // ---- V2 ----
        public ICollection<VenueOperatingHour> OperatingHours { get; set; }
            = new List<VenueOperatingHour>();

        public ICollection<VenueExternalBookingLink> ExternalBookingLinks { get; set; }
            = new List<VenueExternalBookingLink>();

        public VenuePartnership? Partnership { get; set; }

        public ICollection<SubscriptionPlan> SubscriptionPlans { get; set; }
            = new List<SubscriptionPlan>();
    }
}
