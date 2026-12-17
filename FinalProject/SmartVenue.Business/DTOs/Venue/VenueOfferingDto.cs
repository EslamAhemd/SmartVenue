namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueOfferingDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal BasePrice { get; set; }
        public bool IsActive { get; set; }
    }
}
