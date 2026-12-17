using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.VenueEmployee
{
    public class VenueEmployeeDto
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        public string EmployeeName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public int VenueId { get; set; }

        public bool IsActive { get; set; }

        public bool CanScanTickets { get; set; }

        public bool CanRegisterWalkIn { get; set; }

        public bool CanAdjustOccupancy { get; set; }
        public bool CanConfirmCashPayments { get; set; }
    }
}
