using System;
using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.Booking
{
    public class CreateBookingViewModel
    {
        public int VenueId { get; set; }
        public string VenueName { get; set; } = string.Empty;
        public string VenueAddress { get; set; } = string.Empty;
        public string VenueCity { get; set; } = string.Empty;

        public int VenueOfferingId { get; set; }
        public string OfferingName { get; set; } = string.Empty;

        public int SessionOccurrenceId { get; set; }
        public string SessionName { get; set; } = string.Empty;
        public DateTime StartAt { get; set; }
        public DateTime EndAt { get; set; }
        public int AvailableCapacity { get; set; }

        public int MaxPartySize { get; set; } = 10;
        public int CancellationCutoffMinutes { get; set; } = 60;

        public List<BookingTicketSelectionItem> Items { get; set; } = new();
    }

    public class BookingTicketSelectionItem
    {
        public int SessionTicketTypeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
    }
}
