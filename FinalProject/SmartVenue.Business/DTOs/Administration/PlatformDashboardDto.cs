using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public sealed class PlatformDashboardDto
    {
        public int TotalUsers { get; set; }
        public IReadOnlyDictionary<string, int> UsersByRole { get; set; } = new Dictionary<string, int>();
        public int TotalVenues { get; set; }
        public int PublishedVenues { get; set; }
        public int PendingJoinRequests { get; set; }
        public int TotalBookings { get; set; }

        /// <summary>People currently inside venues (sum of PartySize for open visits).</summary>
        public int PeopleInsideNow { get; set; }
        public DateTime GeneratedAtUtc { get; set; }
    }
}
