using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Booking
{
    public class CreateBookingDto
    {
        public int VenueId { get; set; }
        public int VenueOfferingId { get; set; }
        public int SessionOccurrenceId { get; set; }

        public List<CreateBookingItemDto> Items { get; set; } = new();

        public BookingSource Source { get; set; } = BookingSource.Online;
        public string? WalkInName { get; set; }
        public string? WalkInPhone { get; set; }

  
        public int? HoldMinutesOverride { get; set; }
    }

    public class CreateBookingItemDto
    {
        public int SessionTicketTypeId { get; set; }
        public int Quantity { get; set; }
    }
}