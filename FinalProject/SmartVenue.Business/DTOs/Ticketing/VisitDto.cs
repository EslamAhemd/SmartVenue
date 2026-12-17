using System;
using System.Collections.Generic;
using System.Text;

using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Ticketing
{
    public class VisitDto
    {
        public int Id { get; set; }

        public int? BookingId { get; set; }
        public int VenueId { get; set; }
        public int? SessionOccurrenceId { get; set; }

        public int PartySize { get; set; }

        public VisitStatus Status { get; set; }

        public DateTime CheckInAt { get; set; }
        public DateTime? CheckOutAt { get; set; }

        public int? CheckedInByEmployeeId { get; set; }
        public int? CheckedOutByEmployeeId { get; set; }

        public EntryMethod EntryMethod { get; set; }
        public ExitMethod? ExitMethod { get; set; }
    }
}
