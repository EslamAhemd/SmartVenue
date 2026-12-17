using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenueOperatingHourDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }

        [Required]
        public DayOfWeek DayOfWeek { get; set; }

        [Required]
        public TimeOnly OpenTime { get; set; } = new TimeOnly(9, 0);

        [Required]
        public TimeOnly CloseTime { get; set; } = new TimeOnly(22, 0);

        public bool IsClosed { get; set; }
    }
}
