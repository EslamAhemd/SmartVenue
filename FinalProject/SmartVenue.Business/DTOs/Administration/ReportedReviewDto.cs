using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class ReportedReviewDto
    {
        public int ReportId { get; set; }
        public int ReviewId { get; set; }
        public int VenueId { get; set; }
        public string VenueName { get; set; } = string.Empty;
        public int Rating { get; set; }
        public string? Comment { get; set; }
        public ReviewStatus ReviewStatus { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? Details { get; set; }
        public ReportStatus ReportStatus { get; set; }
        public DateTime ReportedAt { get; set; }
    }

    public class ResolveReviewReportDto
    {
        /// <summary>null = dismiss the report (review stays published). Hidden or Removed = act on the review.</summary>
        public ReviewStatus? NewReviewStatus { get; set; }

        [MaxLength(1000)]
        public string? ResolutionNote { get; set; }
    }
}
