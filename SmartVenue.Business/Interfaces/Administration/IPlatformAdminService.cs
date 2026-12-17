using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.DTOs.Identity;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Administration
{
    public interface IPlatformAdminService
    {
        // ---- Ready in this drop ----
        Task<PlatformStatisticsDto> GetPlatformStatisticsAsync(CancellationToken ct = default);
        /// <summary>Monthly new users, new venues and paid revenue for the last N months.</summary>
        Task<IReadOnlyList<ChartSeriesDto>> GetPlatformSeriesAsync(int months = 6, CancellationToken ct = default);
        Task<PagedResultDto<PlatformVenueListItemDto>> GetAllPlatformVenuesAsync(PlatformVenueFilterDto filter, CancellationToken ct = default);
        Task<PagedResultDto<UserDto>> GetAllPlatformUsersAsync(UserListFilterDto filter, CancellationToken ct = default);
        Task<IReadOnlyList<PlatformSettingDto>> GetPlatformSettingsAsync(CancellationToken ct = default);
        Task<OperationResultDto<PlatformSettingDto>> UpdatePlatformSettingAsync(string key, string value, CancellationToken ct = default);

        // ---- New methods that wait for other members' interfaces (see PlatformAdminService.Integrations.cs) ----
        /// <summary>Needs Member 4's IReviewService.</summary>
        Task<IReadOnlyList<ReportedReviewDto>> GetReportedReviewsAsync(ReportStatus? status = null, CancellationToken ct = default);

        /// <summary>Dismiss the report, or hide/remove the review. Needs Member 4's IReviewService (+ UpdateVenueRatingAsync).</summary>
        Task<OperationResultDto> ResolveReviewReportAsync(int reportId, ResolveReviewReportDto dto, CancellationToken ct = default);

        /// <summary>Needs Member 2's GetBookingStatsAsync / GetRevenueAsync and Member 3's GetVisitStatsAsync.</summary>
        Task<OwnerDashboardDto> GetOwnerDashboardAsync(int venueId, DateTime? from = null, DateTime? to = null, CancellationToken ct = default);
    }
}
