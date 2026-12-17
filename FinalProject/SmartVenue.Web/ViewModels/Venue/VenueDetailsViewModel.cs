
using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.DTOs.Subscriptions;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class VenueDetailsViewModel
    {
        public VenueDetailsDto Venue { get; set; } = new();

        public List<SessionOccurrenceDto> UpcomingOccurrences { get; set; } = new();

        public List<SubscriptionPlanDto> SubscriptionPlans { get; set; } = new();
    }
}
