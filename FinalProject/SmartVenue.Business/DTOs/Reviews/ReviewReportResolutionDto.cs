using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Reviews
{
    public class ReviewReportResolutionDto
    {
        public int ReportId { get; set; }
        public int ReviewId { get; set; }
        public int VenueId { get; set; }
        public ReviewStatus ReviewStatus { get; set; }
        public ReportStatus ReportStatus { get; set; }
    }
}
