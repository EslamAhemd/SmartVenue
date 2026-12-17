
namespace SmartVenue.Business.DTOs.Booking
{
    public class BookingDto
    {
        public int BookingId { get; set; }
        public int? CustomerId { get; set; }
        public string BookingCode { get; set; } = string.Empty;

        public int VenueId { get; set; }
        public string VenueName { get; set; } = string.Empty;

        public int VenueOfferingId { get; set; }
        public int SessionOccurrenceId { get; set; }

        public int TotalPeople { get; set; }
        public decimal TotalAmount { get; set; }

        public string Status { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;

        public DateTime BookingDate { get; set; }
        public DateTime? HoldExpiresAt { get; set; }

        public string? WalkInName { get; set; }
        public string? WalkInPhone { get; set; }

        public int? QrTicketId { get; set; }
        public string? QrTicketStatus { get; set; }
        public string? QrToken { get; set; }

        public List<BookingItemDto> Items { get; set; } = new();
    }

    public class BookingItemDto
    {
        public int SessionTicketTypeId { get; set; }
        public string TicketTypeName { get; set; } = string.Empty;

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
    }
}
