using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class OwnerDashboardDto
    {
        public int VenueId { get; set; }
        public string VenueName { get; set; } = string.Empty;
        public DateTime From { get; set; }
        public DateTime To { get; set; }

        // Bookings (Member 2)
        public int TotalBookings { get; set; }
        public int ConfirmedBookings { get; set; }
        public int CancelledBookings { get; set; }
        public int ExpiredBookings { get; set; }
        public int NoShowBookings { get; set; }
        public int WalkInBookings { get; set; }

        // Revenue (Member 2)
        public decimal TotalRevenue { get; set; }
        public decimal CashRevenue { get; set; }
        public decimal SimulatedRevenue { get; set; }

        // Visits (Member 3)
        public int TotalVisits { get; set; }
        public int SubscriptionVisits { get; set; }
        public double AveragePartySize { get; set; }
        public int CurrentOccupancy { get; set; }

        // Rating (Venue summary)
        public decimal AverageRating { get; set; }
        public int ReviewCount { get; set; }
    }
}
