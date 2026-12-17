using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Payments;

namespace SmartVenue.Business.Entities.BookingEntities
{
    public class Booking : BaseEntity
    {
        public string BookingCode { get; set; } = string.Empty;

        // V2: null only when Source = WalkIn (CHECK constraint CK_Booking_CustomerOrWalkIn).
        public int? CustomerId { get; set; }
        public ApplicationUser? Customer { get; set; }

        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int VenueOfferingId { get; set; }
        public VenueOffering VenueOffering { get; set; } = null!;

        public int SessionOccurrenceId { get; set; }
        public SessionOccurrence SessionOccurrence { get; set; } = null!;

        public int TotalPeople { get; set; }
        public decimal TotalAmount { get; set; }
        public BookingStatus Status { get; set; } = BookingStatus.Pending;

        // V2: Pending bookings of venues with RequiresPayment hold seats until this time.
        public DateTime? HoldExpiresAt { get; set; }
        public DateTime? CancelledAt { get; set; }

        // ---- V2 ----
        public BookingSource Source { get; set; } = BookingSource.Online;
        public string? WalkInName { get; set; }
        public string? WalkInPhone { get; set; }

        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public ICollection<BookingItem> Items { get; set; } = new List<BookingItem>();
        public ICollection<BookingStatusHistory> StatusHistory { get; set; } = new List<BookingStatusHistory>();
        public QrTicket? QrTicket { get; set; }
        public ICollection<Visit> Visits { get; set; } = new List<Visit>();
        public ICollection<PaymentTransaction> Payments { get; set; } = new List<PaymentTransaction>();
    }
}
