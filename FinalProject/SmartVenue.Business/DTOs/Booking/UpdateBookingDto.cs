
namespace SmartVenue.Business.DTOs.Booking
{
    public class UpdateBookingDto
    {
        public List<CreateBookingItemDto> Items { get; set; } = new();
    }
}
