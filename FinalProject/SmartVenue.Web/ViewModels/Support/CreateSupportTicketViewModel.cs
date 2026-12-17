using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.Enums;

namespace SmartVenue.Web.ViewModels.Support
{
    public class CreateSupportTicketViewModel
    {
        public int VenueId { get; set; }
        public int? RelatedBookingId { get; set; }

        [Required]
        public SupportTicketType Type { get; set; } = SupportTicketType.Inquiry;

        [Required]
        public SupportTarget RoutedTo { get; set; } = SupportTarget.VenueStaff;

        [Required, StringLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, StringLength(2000)]
        public string Body { get; set; } = string.Empty;

        public IFormFile? Image { get; set; }
    }
}
