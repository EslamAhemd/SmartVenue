using System;
using System.Collections.Generic;
using System.Text;

using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Business.DTOs.VenueEmployee
{
    public class CreateVenueEmployeeDto
    {
        [Required]
        public int UserId { get; set; }

        [Required]
        public int VenueId { get; set; }

        public bool CanScanTickets { get; set; } = true;

        public bool CanRegisterWalkIn { get; set; }

        public bool CanAdjustOccupancy { get; set; }
        public bool CanConfirmCashPayments { get; set; }
    }
}
