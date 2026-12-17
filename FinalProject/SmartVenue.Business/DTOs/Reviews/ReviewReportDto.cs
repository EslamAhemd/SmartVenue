using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class ReviewReportDto
    {
        public int Id { get; set; }

        public int ReviewId { get; set; }
        public int ReporterId { get; set; }

        public string Reason { get; set; } = string.Empty;
        public string? Details { get; set; }

        public string Status { get; set; } = string.Empty;

        public int? ResolvedByUserId { get; set; }
        public string? ResolutionNote { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }
}
