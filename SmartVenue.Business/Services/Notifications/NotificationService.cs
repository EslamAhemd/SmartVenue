using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartVenue.Business.Common;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.Entities.Notifications;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Notifications
{
    public class NotificationService : INotificationService
    {
        private const int BatchSize = 20; //V3
        private const int MaxAttempts = 5;  //V3

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        // V3
        private readonly IEmailSender _emailSender;
        private readonly EmailSettings _emailSettings;

        public NotificationService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IEmailSender emailSender,
            IOptions<EmailSettings> emailOptions)
        {
            _context = context;
            _currentUser = currentUser;
            _emailSender = emailSender;
            _emailSettings = emailOptions.Value;
        }

        public async Task SendNotificationAsync(
            SendNotificationDto dto)
        {
            ArgumentNullException.ThrowIfNull(dto);

            var notification = new Notification
            {
                UserId = dto.UserId,
                Type = dto.Type,
                Title = dto.Title,
                Message = dto.Message,
                RelatedEntityType = dto.RelatedEntityType,
                RelatedEntityId = dto.RelatedEntityId,
                IsRead = false
            };

            _context.Notifications.Add(notification);

            var email = await _context.ApplicationUsers
                .AsNoTracking()
                .Where(u => u.Id == dto.UserId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrWhiteSpace(email))
            {
                _context.NotificationDeliveries.Add(new NotificationDelivery
                {
                    Notification = notification,
                    UserId = dto.UserId,
                    Channel = NotificationChannel.Email,
                    ToAddress = email,
                    Subject = $"SmartVenue - {dto.Title}",
                    Body = EmailTemplates.BuildBody(dto.Title, dto.Message, BuildLink(dto)),
                    TemplateKey = EmailTemplates.GetKey(dto.Type),
                    Status = DeliveryStatus.Pending,
                    NextAttemptAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
        }

        public async Task<List<NotificationDto>> GetUserNotificationsAsync(
            int userId)
        {
            return await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Select(n => new NotificationDto
                {
                    Id = n.Id,
                    Type = n.Type,
                    Title = n.Title,
                    Message = n.Message,
                    RelatedEntityType = n.RelatedEntityType,
                    RelatedEntityId = n.RelatedEntityId,
                    IsRead = n.IsRead,
                    CreatedAt = n.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<bool> MarkNotificationAsReadAsync(
            int notificationId)
        {
            var currentUserId = _currentUser.UserId;

            if (currentUserId is null)
                return false;

            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n =>
                    n.Id == notificationId &&
                    n.UserId == currentUserId.Value);

            if (notification is null)
                return false;

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return true;
        }


        public async Task DispatchPendingDeliveriesAsync()
        {
            var now = DateTime.UtcNow;

            var due = await _context.NotificationDeliveries
                .Where(d => d.Channel == NotificationChannel.Email &&
                            (d.Status == DeliveryStatus.Pending ||
                             d.Status == DeliveryStatus.Failed) &&
                            (d.NextAttemptAt == null || d.NextAttemptAt <= now))
                .OrderBy(d => d.CreatedAt)
                .Take(BatchSize)
                .ToListAsync();

            foreach (var delivery in due)
            {
                delivery.AttemptCount++;

                try
                {
                    await _emailSender.SendAsync(new EmailMessageDto
                    {
                        ToAddress = delivery.ToAddress,
                        Subject = delivery.Subject,
                        Body = delivery.Body
                    });

                    delivery.Status = DeliveryStatus.Sent;
                    delivery.SentAt = DateTime.UtcNow;
                    delivery.NextAttemptAt = null;
                    delivery.LastError = null;
                }
                catch (Exception ex)
                {
                    delivery.LastError = Truncate(ex.Message, 1000);

                    if (delivery.AttemptCount >= MaxAttempts)
                    {
                        delivery.Status = DeliveryStatus.Abandoned;
                        delivery.NextAttemptAt = null;
                    }
                    else
                    {
                        delivery.Status = DeliveryStatus.Failed;
                        delivery.NextAttemptAt = DateTime.UtcNow.AddMinutes(
                            Math.Pow(2, delivery.AttemptCount));
                    }
                }

                await _context.SaveChangesAsync();
            }
        }
        // Send email V3 
        public async Task<List<NotificationDeliveryDto>> GetFailedDeliveriesAsync()
        {
            return await _context.NotificationDeliveries
                .AsNoTracking()
                .Where(d => d.Status == DeliveryStatus.Failed ||
                            d.Status == DeliveryStatus.Abandoned)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new NotificationDeliveryDto
                {
                    Id = d.Id,
                    NotificationId = d.NotificationId,
                    UserId = d.UserId,
                    Channel = d.Channel.ToString(),
                    ToAddress = d.ToAddress,
                    Subject = d.Subject,
                    TemplateKey = d.TemplateKey,
                    Status = d.Status.ToString(),
                    AttemptCount = d.AttemptCount,
                    NextAttemptAt = d.NextAttemptAt,
                    LastError = d.LastError,
                    CreatedAt = d.CreatedAt,
                    SentAt = d.SentAt
                })
                .ToListAsync();
        }
        // ---------------- helpers ----------------

        // Link to the page not the row of Qr
        private string? BuildLink(SendNotificationDto dto)
        {
            var baseUrl = _emailSettings.PublicBaseUrl?.TrimEnd('/');

            if (string.IsNullOrWhiteSpace(baseUrl))
                return null;

            var path = dto.RelatedEntityType switch
            {
                "Booking" when dto.RelatedEntityId.HasValue =>
                    $"/Booking/Details/{dto.RelatedEntityId}",
                "SupportTicket" when dto.RelatedEntityId.HasValue =>
                    $"/Support/Details/{dto.RelatedEntityId}",
                "WaitingListEntry" => "/WaitingList",
                _ => "/Notification"
            };

            return baseUrl + path;
        }

        private static string Truncate(string text, int max)
        {
            return text.Length <= max ? text : text[..max];
        }
    }
}
