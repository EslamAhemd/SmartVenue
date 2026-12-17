using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.VenueEmployee
{
    public class UpdateVenueEmployeeDto
    {
        public bool IsActive { get; set; }

        public bool CanScanTickets { get; set; }

        public bool CanRegisterWalkIn { get; set; }

        public bool CanAdjustOccupancy { get; set; }
        public bool CanConfirmCashPayments { get; set; }
    }
}
