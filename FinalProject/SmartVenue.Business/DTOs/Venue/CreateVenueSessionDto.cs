using System;
using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class CreateVenueSessionDto
    {
        [Required(ErrorMessage = "Venue ID is required")]
        public int VenueId { get; set; }

        [Required(ErrorMessage = "Offering ID is required")]
        public int VenueOfferingId { get; set; }

        [Required(ErrorMessage = "Session name is required")]
        [MaxLength(100, ErrorMessage = "Session name cannot exceed 100 characters")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Start time is required")]
        public TimeOnly StartTime { get; set; }

        [Required(ErrorMessage = "End time is required")]
        public TimeOnly EndTime { get; set; }

        public WeekDays DaysOfWeek { get; set; } = WeekDays.All;

        [Range(1, 5000, ErrorMessage = "Default capacity must be between 1 and 5000")]
        public int DefaultCapacity { get; set; } = 20;

        public bool IsActive { get; set; } = true;
    }
}
