namespace SmartVenue.Business.DTOs.Ticketing
{
    public class VisitStatsDto
    {
        public int VenueId { get; set; }
        public int TotalVisits { get; set; }
        public int SubscriptionVisits { get; set; }
        public double AveragePartySize { get; set; }
    }
}
