using SmartVenue.Business.DTOs.Ticketing;

namespace SmartVenue.Web.ViewModels.Visits
{
    public class VisitDashboardViewModel
    {
        public int VenueId { get; set; }

        public int CurrentOccupancy { get; set; }

        public int TotalCapacity { get; set; }

        public int AvailableCapacity =>
            Math.Max(0, TotalCapacity - CurrentOccupancy);

        public IReadOnlyList<VisitDto> ActiveVisits { get; set; }
            = new List<VisitDto>();

        public int ActiveVisitsCount => ActiveVisits.Count;

        public int TotalPeopleInside =>
            ActiveVisits.Sum(x => x.PartySize);
    }
}