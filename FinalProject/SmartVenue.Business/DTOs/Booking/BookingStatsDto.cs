namespace SmartVenue.Business.DTOs.Booking
{
    public class BookingStatsDto
    {
        public int TotalBookings { get; set; }

        public int PendingBookings { get; set; }

        public int ConfirmedBookings { get; set; }

        public int CancelledBookings { get; set; }

        public int CompletedBookings { get; set; }

        public int ExpiredBookings { get; set; }

        public int NoShowBookings { get; set; }

        public int WalkInBookings { get; set; }
    }
}