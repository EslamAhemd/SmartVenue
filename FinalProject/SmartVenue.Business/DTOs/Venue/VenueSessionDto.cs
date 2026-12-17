using System;
using System.Collections.Generic;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueSessionDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }
        public int VenueOfferingId { get; set; }
        public string OfferingName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public WeekDays DaysOfWeek { get; set; }
        public int DefaultCapacity { get; set; }
        public bool IsActive { get; set; }
        public List<SessionTicketTypeDto> TicketTypes { get; set; } = new();
    }
}
