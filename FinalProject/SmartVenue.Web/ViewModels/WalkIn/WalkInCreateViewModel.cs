using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Web.ViewModels.WalkIn
{
    public class WalkInCreateViewModel
    {
        public int VenueId { get; set; }

        public string VenueName { get; set; } = string.Empty;

        [Required]
        [StringLength(150, MinimumLength = 2)]
        public string WalkInName { get; set; } = string.Empty;

        [Phone]
        [StringLength(20)]
        public string? WalkInPhone { get; set; }

        [Required]
        public int SessionOccurrenceId { get; set; }

        public List<SessionOccurrenceDto> Occurrences { get; set; } = new();

        public List<WalkInTicketItemViewModel> Items { get; set; } = new();
    }

    public class WalkInTicketItemViewModel
    {
        public int SessionTicketTypeId { get; set; }

        public string TicketTypeName { get; set; } = string.Empty;

        public decimal Price { get; set; }

        [Range(0, 100)]
        public int Quantity { get; set; }
    }
}