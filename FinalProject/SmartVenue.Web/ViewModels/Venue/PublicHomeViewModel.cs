using System.Collections.Generic;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.Venue
{
    public class PublicHomeViewModel
    {
        public List<VenueListItemDto> FeaturedVenues { get; set; } = new();
        public string? SearchWhat { get; set; }
        public string? SearchWhere { get; set; }
        public string? SelectedCategory { get; set; }
    }
}
