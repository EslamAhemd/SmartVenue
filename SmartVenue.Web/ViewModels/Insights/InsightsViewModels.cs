using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.Occupancy;
using SmartVenue.Business.DTOs.Payments;

namespace SmartVenue.Web.ViewModels.Insights
{
    public sealed class OwnerInsightsViewModel
    {
        public int VenueId { get; set; }
        public int Days { get; set; }
        public List<(int Id, string Name)> Venues { get; set; } = new();
        public OwnerDashboardDto Dashboard { get; set; } = new();
        public List<RevenueSeriesDto> Revenue { get; set; } = new();
        public IReadOnlyList<PeakHourDto> PeakHours { get; set; } = Array.Empty<PeakHourDto>();
        public string? PeakHoursNote { get; set; }
    }

    public sealed class PlatformInsightsViewModel
    {
        public PlatformStatisticsDto Stats { get; set; } = new();
        public IReadOnlyList<ChartSeriesDto> Series { get; set; } = Array.Empty<ChartSeriesDto>();
    }

    public sealed class OperationsViewModel
    {
        public List<RefundDto> Refunds { get; set; } = new();
        public List<NotificationDeliveryDto> FailedDeliveries { get; set; } = new();
    }
}
