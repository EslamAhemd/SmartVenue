using System.ComponentModel.DataAnnotations;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Venue
{
    public class VenuePartnershipDto
    {
        public int Id { get; set; }
        public int VenueId { get; set; }

        public PartnershipStatus Status { get; set; } = PartnershipStatus.Prospect;

        [Range(0, 100, ErrorMessage = "Commission must be between 0 and 100%")]
        public decimal CommissionPercent { get; set; }

        [Range(0, 100000, ErrorMessage = "Service fee cannot be negative")]
        public decimal ServiceFee { get; set; }

        public DateOnly? AgreementStartDate { get; set; }
        public DateOnly? AgreementEndDate { get; set; }

        [MaxLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters")]
        public string? Notes { get; set; }

        public int? ManagedByUserId { get; set; }
    }
}
