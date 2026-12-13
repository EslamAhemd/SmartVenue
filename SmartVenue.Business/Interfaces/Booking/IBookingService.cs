using SmartVenue.Business.DTOs.Booking;

namespace SmartVenue.Business.Interfaces.Booking
{
    public interface IBookingService
    {
        Task<BookingDto> CreateBookingAsync(
            int customerId,
            CreateBookingDto dto);

        Task<BookingDto?> UpdateBookingAsync(
             int bookingId,
             int customerId,
             UpdateBookingDto dto);
        Task<bool> CancelBookingAsync(
            int bookingId,
            int customerId);

        Task<BookingDto?> GetBookingByIdAsync(
            int bookingId);

        Task<List<BookingDto>> GetCustomerBookingsAsync(
            int customerId);

        Task<List<BookingDto>> GetVenueBookingsAsync(
                int venueId);
        Task<BookingStatsDto> GetBookingStatsAsync(
            int venueId,
            DateTime? from = null,
            DateTime? to = null);

        Task<int> GetAvailableCapacityAsync(
            int sessionOccurrenceId);

        Task<bool> ValidateBookingAsync(
            CreateBookingDto dto);


        Task<int> MarkNoShowsAsync();

        Task<int> ExpireStaleBookingsAsync();
        Task<bool> ChangeBookingStatusAsync(
            int bookingId,
            SmartVenue.Business.Enums.BookingStatus newStatus,
            int? changedByUserId,
            string? reason);
    }
}