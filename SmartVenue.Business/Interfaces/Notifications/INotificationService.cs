using SmartVenue.Business.DTOs.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Notifications
{
    public interface INotificationService
    {
        Task SendNotificationAsync(
            SendNotificationDto dto);

        Task<List<NotificationDto>> GetUserNotificationsAsync(
            int userId);

        Task<bool> MarkNotificationAsReadAsync(
            int notificationId);

        Task DispatchPendingDeliveriesAsync(); // V3

        Task<List<NotificationDeliveryDto>> GetFailedDeliveriesAsync(); // V3

    }
}