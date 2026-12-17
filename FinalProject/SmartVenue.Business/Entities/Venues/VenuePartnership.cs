using SmartVenue.Business.Common;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Venues
{
    public class VenuePartnership : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public PartnershipStatus Status { get; set; } = PartnershipStatus.Prospect;

        public decimal CommissionPercent { get; set; }
        public decimal ServiceFee { get; set; }

        public DateOnly? AgreementStartDate { get; set; }
        public DateOnly? AgreementEndDate { get; set; }

        public string? Notes { get; set; }

        public int? ManagedByUserId { get; set; }
    }
}
