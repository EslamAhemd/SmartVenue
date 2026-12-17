using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SmartVenue.Web.Extensions;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;
using SmartVenue.Web.ViewModels.Insights;

namespace SmartVenue.Web.Controllers.Administration
{
    /// <summary>Dashboards with charts (owner, platform) and the failures screen (admin).</summary>
    [Authorize]
    public sealed class InsightsController : Controller
    {
        private readonly IPlatformAdminService _admin;
        private readonly IVenueManagementService _venues;
        private readonly IVenueDiscoveryService _discovery;
        private readonly IPaymentService _payments;
        private readonly IOccupancyService _occupancy;
        private readonly INotificationService _notifications;

        public InsightsController(IPlatformAdminService admin, IVenueManagementService venues,
            IVenueDiscoveryService discovery, IPaymentService payments, IOccupancyService occupancy,
            INotificationService notifications)
        {
            _admin = admin;
            _venues = venues;
            _discovery = discovery;
            _payments = payments;
            _occupancy = occupancy;
            _notifications = notifications;
        }

        [Authorize(Roles = AppRoles.VenueOwner + "," + AppRoles.PlatformAdmin)]
        public async Task<IActionResult> Owner(int? venueId, int days = 30, CancellationToken ct = default)
        {
            days = Math.Clamp(days, 7, 365);
            var isAdmin = User.IsInRole(AppRoles.PlatformAdmin);
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var vm = new OwnerInsightsViewModel { Days = days };
            vm.Venues = isAdmin
                ? (await _discovery.GetAllVenuesAsync()).Select(v => (v.Id, v.Name)).ToList()
                : (await _venues.GetVenuesByOwnerAsync(userId)).Select(v => (v.Id, v.Name)).ToList();

            if (vm.Venues.Count == 0) return View(vm);
            vm.VenueId = venueId is > 0 && vm.Venues.Any(v => v.Id == venueId) ? venueId.Value : vm.Venues[0].Id;

            var to = DateTime.UtcNow;
            var from = to.AddDays(-days);
            vm.Dashboard = await _admin.GetOwnerDashboardAsync(vm.VenueId, from, to, ct);
            vm.Revenue = await _payments.GetRevenueSeriesAsync(vm.VenueId, from, to, groupByMonth: days > 120);
            try
            {
                vm.PeakHours = await _occupancy.GetPeakHoursAsync(vm.VenueId, from, to);
            }
            catch (UnauthorizedAccessException)
            {
                vm.PeakHoursNote = "Peak hours are only visible to the venue owner and its staff.";
            }
            return View(vm);
        }

        [Authorize(Policy = Policies.Admin)]
        public async Task<IActionResult> Platform(CancellationToken ct) => View(new PlatformInsightsViewModel
        {
            Stats = await _admin.GetPlatformStatisticsAsync(ct),
            Series = await _admin.GetPlatformSeriesAsync(6, ct)
        });

        [Authorize(Policy = Policies.Admin)]
        public async Task<IActionResult> Operations() => View(new OperationsViewModel
        {
            Refunds = (await _payments.GetRefundsAsync())
                .Where(r => r.Status is RefundStatus.Pending or RefundStatus.Failed).ToList(),
            FailedDeliveries = await _notifications.GetFailedDeliveriesAsync()
        });

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Policy = Policies.Admin)]
        public async Task<IActionResult> RetryRefund(int id)
        {
            try
            {
                TempData[await _payments.RetryRefundAsync(id) ? "Success" : "Error"] =
                    await Task.FromResult("Refund retry finished. Check the status below.");
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Operations));
        }
    }
}
