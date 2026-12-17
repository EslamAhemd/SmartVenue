using System;
using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class OwnerDashboardViewModel
    {
        public string ActiveTab { get; set; } = "Dashboard";
        public VenueDetailsDto? Venue { get; set; }
        public List<VenueDto> OwnerVenues { get; set; } = new();
        public List<VenueOfferingDto> Offerings { get; set; } = new();
        public List<VenueSessionDto> Sessions { get; set; } = new();
        public List<SessionOccurrenceDto> UpcomingSessions { get; set; } = new();

        public int VisitorsToday { get; set; }
        public int InsideNow { get; set; }
        public int Capacity { get; set; }
        public int BookingsToday { get; set; }
        public decimal RevenueToday { get; set; }
        public int OccupancyPercentage => Capacity > 0 ? (int)Math.Round((double)InsideNow / Capacity * 100) : 0;

        public CreateVenueSessionDto NewSessionInput { get; set; } = new();
    }
}
