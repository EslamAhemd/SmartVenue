using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Reviews
{
    public class ReviewReport : BaseEntity
    {
        public int ReviewId { get; set; }
        public Review Review { get; set; } = null!;

        public int ReporterId { get; set; }
        public ApplicationUser Reporter { get; set; } = null!;

        public string Reason { get; set; } = string.Empty;
        public string? Details { get; set; }

        public ReportStatus Status { get; set; } = ReportStatus.Open;

        public int? ResolvedByUserId { get; set; }
        public string? ResolutionNote { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }
}
