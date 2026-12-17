using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.DTOs.Reviews;

namespace SmartVenue.Business.Interfaces.Reviews
{
    public interface IReviewService
    {
        Task<ReviewDto> CreateReviewAsync(CreateReviewDto dto);
        Task<ReviewDto> UpdateReviewAsync(UpdateReviewDto dto);
        Task<List<ReviewDto>> GetVenueReviewsAsync(int venueId);
        Task<ReviewReportDto> ReportReviewAsync(ReviewReportDto dto);
        Task<ReviewRatingSummaryDto> GetVenueRatingSummaryAsync(int venueId);

        Task<IReadOnlyList<SmartVenue.Business.DTOs.Administration.ReportedReviewDto>> GetReportedReviewsAsync(
            SmartVenue.Business.Enums.ReportStatus? status = null,
            CancellationToken ct = default);

  
        Task<ReviewReportResolutionDto> ResolveReviewReportAsync(
            int reportId,
            SmartVenue.Business.DTOs.Administration.ResolveReviewReportDto dto,
            int resolvedByUserId,
            CancellationToken ct = default);
    }
}
