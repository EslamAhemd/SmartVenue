namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueDashboardStatsDto
    {
        public int VisitorsToday { get; set; }
        public int InsideNow { get; set; }
        public int BookingsToday { get; set; }
        public decimal RevenueToday { get; set; }
    }
}
