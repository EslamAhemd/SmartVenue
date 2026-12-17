using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public sealed class PlatformStatisticsDto
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public IReadOnlyDictionary<string, int> UsersByRole { get; set; } = new Dictionary<string, int>();

        public int TotalVenues { get; set; }
        public int PublishedVenues { get; set; }
        public int ContractedVenues { get; set; }
        public int NonContractedVenues { get; set; }

        public int PendingJoinRequests { get; set; }

        public int TotalBookings { get; set; }
        public IReadOnlyDictionary<string, int> BookingsByStatus { get; set; } = new Dictionary<string, int>();

        public int ActiveSubscriptions { get; set; }
        public decimal PaidRevenue { get; set; }

        public int OpenSupportTickets { get; set; }
        public int OpenReviewReports { get; set; }

        /// <summary>People currently inside venues (sum of PartySize for open visits).</summary>
        public int PeopleInsideNow { get; set; }

        public DateTime GeneratedAtUtc { get; set; }
    }
}
