namespace SmartVenue.Business.DTOs.Occupancy
{
    public class OccupancyHistoryDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }
        public int OccupancyCount { get; set; }
        public int Delta { get; set; }
        public int? VisitId { get; set; }
        public DateTime RecordedAt { get; set; }
    }
}
