using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Notifications;

namespace SmartVenue.Web.Controllers.Notifications
{
    [Authorize]
    public class NotificationController : Controller
    {
        private readonly INotificationService _notificationService;
        private readonly ICurrentUserService _currentUser;

        public NotificationController(
            INotificationService notificationService,
            ICurrentUserService currentUser)
        {
            _notificationService = notificationService;
            _currentUser = currentUser;
        }

        // GET: Notification
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _currentUser.UserId;

            if (userId is null)
                return Unauthorized();

            var notifications = await _notificationService
                .GetUserNotificationsAsync(userId.Value);

            return View(notifications);
        }

        // POST: Notification/MarkAsRead/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            await _notificationService.MarkNotificationAsReadAsync(id);

            return RedirectToAction(nameof(Index));
        }
    }
}
