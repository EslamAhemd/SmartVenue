namespace SmartVenue.Business.DTOs.Venue
{
    public class SessionTicketTypeDto
    {
        public int Id { get; set; }
        public int VenueSessionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public bool IsActive { get; set; }
    }
}
