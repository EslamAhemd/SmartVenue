using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.DTOs.Support;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Support;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Notifications;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Support;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Support
{
    public class SupportService : ISupportService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly INotificationService _notifications;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IVenueManagementService _venues;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly IVenueEmployeeService _employees;
        private readonly IBookingService _bookings;

        public SupportService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            UserManager<ApplicationUser> userManager,
            INotificationService notifications,
            IVenueManagementService venues,
            IVenueCatalogService venueCatalog,
            IVenueEmployeeService employees,
            IBookingService bookings)
        {
            _venues = venues;
            _venueCatalog = venueCatalog;
            _employees = employees;
            _bookings = bookings;
            _context = context;
            _currentUser = currentUser;
            _userManager = userManager;
            _notifications = notifications;
        }

        //create support ticket 1st msg
        public async Task<SupportTicketDto> CreateSupportTicketAsync(
            CreateSupportTicketDto dto)
        {
            var userId = RequireUserId();

            if (string.IsNullOrWhiteSpace(dto.Subject))
                throw new Exception("Subject is required.");

            if (string.IsNullOrWhiteSpace(dto.Body))
                throw new Exception("Message body is required.");

            if (!Enum.IsDefined(dto.Type) || !Enum.IsDefined(dto.RoutedTo))
                throw new Exception("Invalid ticket type or target.");

            // Routing data comes from the Venues interface (V2 contract), not from its tables.
            var venueExists = await _venues.GetVenueByIdAsync(dto.VenueId) != null;

            if (!venueExists)
                throw new Exception("Venue not found.");

            if (dto.RelatedBookingId.HasValue)
            {
                var booking = await _bookings.GetBookingByIdAsync(dto.RelatedBookingId.Value);

                if (booking == null)
                    throw new Exception("Booking not found.");

                if (booking.CustomerId != userId)
                    throw new UnauthorizedAccessException(
                        "You are not allowed to use this booking.");

                if (booking.VenueId != dto.VenueId)
                    throw new Exception(
                        "The booking does not belong to this venue.");
            }

            var now = DateTime.UtcNow;
            var ticket = new SupportTicket
            {
                TicketCode = GenerateTicketCode(),
                VenueId = dto.VenueId,
                CreatedByUserId = userId,
                Type = dto.Type,
                Subject = dto.Subject.Trim(),
                RelatedBookingId = dto.RelatedBookingId,
                RoutedTo = dto.RoutedTo,
                Status = SupportTicketStatus.Open,
                CreatedAt = now,
                CreatedBy = userId
            };

            ticket.Messages.Add(new SupportMessage
            {
                SenderUserId = userId,
                Body = dto.Body.Trim(),
                CreatedAt = now,
                CreatedBy = userId
            });

            await _context.SupportTickets.AddAsync(ticket);
            await _context.SaveChangesAsync();
            return await MapWithMessagesAsync(ticket, ticket.Messages);
        }
        //get support ticket by id with msg
        public async Task<SupportTicketDto?> GetSupportTicketByIdAsync(
            int ticketId)
        {
            var userId = RequireUserId();

            var ticket = await _context.SupportTickets
                .AsNoTracking()
                .Include(t => t.Messages)
                .Include(t => t.Attachments)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return null;

            var isCreator = ticket.CreatedByUserId == userId;
            var canManage = await CanManageAsync(ticket, userId);

            if (!isCreator && !canManage)
                throw new UnauthorizedAccessException(
                    "You are not allowed to view this ticket.");

            return await MapWithMessagesAsync(ticket, ticket.Messages);
        }
        //get all support tickets created by current user
        public async Task<List<SupportTicketDto>> GetUserSupportTicketsAsync()
        {
            var userId = RequireUserId();
            var tickets = await _context.SupportTickets
                .AsNoTracking()
                .Where(t => t.CreatedByUserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
            return tickets.Select(MapTicket).ToList();
        }
        //inbox-> see tickets routed 
        public async Task<List<SupportTicketDto>> GetSupportInboxAsync(
            int? venueId = null)
        {
            var userId = RequireUserId();
            var isAdmin = await IsPlatformAdminAsync(userId);

            var ownedVenueIds = await _venueCatalog.GetOwnedVenueIdsAsync(userId);

            var staffVenueIds = await _employees.GetEmployeeVenueIdsAsync(userId);

            var query = _context.SupportTickets
                .AsNoTracking()
                .Where(t =>
                    (t.RoutedTo == SupportTarget.PlatformAdmin && isAdmin) ||
                    (t.RoutedTo == SupportTarget.VenueOwner &&
                        ownedVenueIds.Contains(t.VenueId)) ||
                    (t.RoutedTo == SupportTarget.VenueStaff &&
                        (ownedVenueIds.Contains(t.VenueId) ||
                         staffVenueIds.Contains(t.VenueId))));

            if (venueId.HasValue)
                query = query.Where(t => t.VenueId == venueId.Value);

            var tickets = await query
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();
            return tickets.Select(MapTicket).ToList();
        }
        // reply to support ticket
        public async Task<SupportMessageDto> ReplyToSupportTicketAsync(
    int ticketId,
    string body)
        {
            var userId = RequireUserId();

            if (string.IsNullOrWhiteSpace(body))
                throw new Exception("Reply text is required.");

            var ticket = await _context.SupportTickets
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                throw new Exception("Support ticket not found.");

            var isCreator = ticket.CreatedByUserId == userId;
            var isStaff = !isCreator && await CanManageAsync(ticket, userId);

            if (!isCreator && !isStaff)
                throw new UnauthorizedAccessException(
                    "You are not allowed to reply to this ticket.");

            if (ticket.Status == SupportTicketStatus.Closed)
                throw new Exception("This ticket is closed.");

            var now = DateTime.UtcNow;
            var message = new SupportMessage
            {
                TicketId = ticket.Id,
                SenderUserId = userId,
                Body = body.Trim(),
                CreatedAt = now,
                CreatedBy = userId
            };

            await _context.SupportMessages.AddAsync(message);

            if (isStaff)
            {
                if (ticket.Status == SupportTicketStatus.Open)
                    ticket.Status = SupportTicketStatus.Replied;
            }
            else if (ticket.Status != SupportTicketStatus.Open)
            {
                ticket.Status = SupportTicketStatus.Open; // customer replied
                ticket.ResolvedAt = null;
            }

            ticket.UpdatedAt = now;
            ticket.UpdatedBy = userId;
            await _context.SaveChangesAsync();

            // Notify the customer only after the reply is saved.
            if (isStaff)
            {
                await _notifications.SendNotificationAsync(new SendNotificationDto
                {
                    UserId = ticket.CreatedByUserId,
                    Type = NotificationType.SupportReply,
                    Title = "New reply on your ticket",
                    Message = $"Your ticket {ticket.TicketCode} has a new reply.",
                    RelatedEntityType = "SupportTicket",
                    RelatedEntityId = ticket.Id
                });
            }

            var senderName = await _context.ApplicationUsers
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync() ?? string.Empty;

            return new SupportMessageDto
            {
                Id = message.Id,
                TicketId = message.TicketId,
                SenderUserId = message.SenderUserId,
                SenderName = senderName,
                Body = message.Body,
                CreatedAt = message.CreatedAt
            };
        }
        // Assign support ticket to  user
        public async Task<bool> AssignSupportTicketAsync(
            int ticketId,
            int assigneeUserId)
        {
            var userId = RequireUserId();
            var ticket = await _context.SupportTickets
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return false;

            if (!await CanManageAsync(ticket, userId))
                throw new UnauthorizedAccessException(
                    "You are not allowed to manage this ticket.");

            bool assigneeAllowed;
            if (ticket.RoutedTo == SupportTarget.PlatformAdmin)
            {
                assigneeAllowed = await IsPlatformAdminAsync(assigneeUserId);
            }
            else
            {
                assigneeAllowed =
                    await IsVenueOwnerAsync(ticket.VenueId, assigneeUserId) ||
                    await IsVenueEmployeeAsync(ticket.VenueId, assigneeUserId);
            }

            if (!assigneeAllowed)
                throw new Exception(
                    "The selected user cannot handle this ticket.");

            ticket.AssignedToUserId = assigneeUserId;
            ticket.UpdatedAt = DateTime.UtcNow;
            ticket.UpdatedBy = userId;
            await _context.SaveChangesAsync();
            return true;
        }
        // Change support ticket status
        public async Task<bool> ChangeSupportTicketStatusAsync(
            int ticketId,
            SupportTicketStatus status)
        {
            var userId = RequireUserId();
            var ticket = await _context.SupportTickets
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return false;

            var isCreator = ticket.CreatedByUserId == userId;
            var canManage = await CanManageAsync(ticket, userId);


            if (!canManage &&
                !(isCreator && status == SupportTicketStatus.Closed))
                throw new UnauthorizedAccessException(
                    "You are not allowed to change this ticket.");

            if (ticket.Status == status)
                return true;

            var now = DateTime.UtcNow;
            ticket.Status = status;
            ticket.ResolvedAt =
                status == SupportTicketStatus.Resolved ||
                status == SupportTicketStatus.Closed
                    ? (DateTime?)now
                    : null;
            ticket.UpdatedAt = now;
            ticket.UpdatedBy = userId;

            await _context.SaveChangesAsync();
            return true;
        }

        private const long MaxAttachmentBytes = 5 * 1024 * 1024;

        // Records the metadata of an image attachment.
        // The file itself is saved by the Web layer.
        public async Task<int> AddSupportAttachmentAsync(
            int ticketId,
            int? messageId,
            string fileName,
            string storagePath,
            string contentType,
            long sizeBytes)
        {
            var userId = RequireUserId();

            if (string.IsNullOrWhiteSpace(fileName) ||
                string.IsNullOrWhiteSpace(storagePath))
                throw new Exception("File name and storage path are required.");

            if (string.IsNullOrWhiteSpace(contentType) ||
                !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                throw new Exception("Only image attachments are allowed.");

            if (sizeBytes <= 0 || sizeBytes > MaxAttachmentBytes)
                throw new Exception("Invalid file size (max 5 MB).");

            var ticket = await _context.SupportTickets
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                throw new Exception("Support ticket not found.");

            if (ticket.CreatedByUserId != userId &&
                !await CanManageAsync(ticket, userId))
                throw new UnauthorizedAccessException(
                    "You are not allowed to add attachments to this ticket.");

            if (messageId.HasValue)
            {
                var messageOk = await _context.SupportMessages.AnyAsync(m =>
                    m.Id == messageId.Value && m.TicketId == ticketId);

                if (!messageOk)
                    throw new Exception("Message does not belong to this ticket.");
            }

            var attachment = new SupportAttachment
            {
                TicketId = ticketId,
                MessageId = messageId,
                FileName = Path.GetFileName(fileName),
                StoragePath = storagePath,
                ContentType = contentType,
                SizeBytes = sizeBytes,
                UploadedByUserId = userId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId
            };

            await _context.SupportAttachments.AddAsync(attachment);
            await _context.SaveChangesAsync();

            return attachment.Id;
        }

        // Venue channels plus the platform channels (VenueId == null)
        public async Task<List<SupportContactChannelDto>> GetSupportContactChannelsAsync(
            int? venueId)
        {
            var channels = await _context.SupportContactChannels
                .AsNoTracking()
                .Where(c => c.IsActive &&
                    (c.VenueId == null ||
                     (venueId.HasValue && c.VenueId == venueId.Value)))
                .OrderBy(c => c.VenueId == null)
                .ToListAsync();

            return channels.Select(MapChannel).ToList();
        }

        public async Task<SupportContactChannelDto> SaveSupportContactChannelAsync(
            SupportContactChannelDto dto)
        {
            var userId = RequireUserId();

            if (!Enum.IsDefined(dto.ChannelType))
                throw new Exception("Invalid channel type.");

            if (!IsAllowedContactUrl(dto.Url))
                throw new Exception("Invalid contact link.");

            var allowed = dto.VenueId.HasValue
                ? await IsVenueOwnerAsync(dto.VenueId.Value, userId) ||
                  await IsPlatformAdminAsync(userId)
                : await IsPlatformAdminAsync(userId);

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You are not allowed to manage this contact channel.");

            var now = DateTime.UtcNow;
            SupportContactChannel channel;

            if (dto.Id > 0)
            {
                channel = await _context.SupportContactChannels
                    .FirstOrDefaultAsync(c => c.Id == dto.Id)
                    ?? throw new Exception("Contact channel not found.");

                if (channel.VenueId != dto.VenueId)
                    throw new Exception("Channel does not belong to this venue.");

                channel.UpdatedAt = now;
                channel.UpdatedBy = userId;
            }
            else
            {
                channel = new SupportContactChannel
                {
                    VenueId = dto.VenueId,
                    CreatedAt = now,
                    CreatedBy = userId
                };

                await _context.SupportContactChannels.AddAsync(channel);
            }

            channel.ChannelType = dto.ChannelType;
            channel.Url = dto.Url.Trim();
            channel.Purpose = dto.Purpose?.Trim();
            channel.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();

            return MapChannel(channel);
        }

        //helper methods 
        private int RequireUserId()
        {
            var userId = _currentUser.UserId;
            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");
            return userId.Value;
        }

        private static string GenerateTicketCode()
        {
            return "TKT-" +
                Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        }
        private async Task<bool> CanManageAsync(
            SupportTicket ticket,
            int userId)
        {
            switch (ticket.RoutedTo)
            {
                case SupportTarget.PlatformAdmin:
                    return await IsPlatformAdminAsync(userId);

                case SupportTarget.VenueOwner:
                    return await IsVenueOwnerAsync(ticket.VenueId, userId);

                case SupportTarget.VenueStaff:
                    return await IsVenueOwnerAsync(ticket.VenueId, userId) ||
                           await IsVenueEmployeeAsync(ticket.VenueId, userId);
                default:
                    return false;
            }
        }

        private async Task<bool> IsVenueOwnerAsync(int venueId, int userId)
        {
            return await _venueCatalog.GetVenueOwnerIdAsync(venueId) == userId;
        }
        private async Task<bool> IsVenueEmployeeAsync(int venueId, int userId)
        {
            return (await _employees.GetActiveEmployeeUserIdsAsync(venueId)).Contains(userId);
        }

        private async Task<bool> IsPlatformAdminAsync(int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            return user != null &&
                   await _userManager.IsInRoleAsync(user, AppRoles.PlatformAdmin);
        }

        private static bool IsAllowedContactUrl(string? url)
        {
            if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri))
                return false;

            return uri.Scheme is "http" or "https" or "mailto" or "tel";
        }

        private static SupportContactChannelDto MapChannel(SupportContactChannel c)
        {
            return new SupportContactChannelDto
            {
                Id = c.Id,
                VenueId = c.VenueId,
                ChannelType = c.ChannelType,
                Url = c.Url,
                Purpose = c.Purpose,
                IsActive = c.IsActive
            };
        }


        private static SupportTicketDto MapTicket(SupportTicket t)
        {
            return new SupportTicketDto
            {
                Id = t.Id,
                TicketCode = t.TicketCode,
                VenueId = t.VenueId,
                CreatedByUserId = t.CreatedByUserId,
                AssignedToUserId = t.AssignedToUserId,
                RelatedBookingId = t.RelatedBookingId,
                Type = t.Type.ToString(),
                RoutedTo = t.RoutedTo.ToString(),
                Status = t.Status.ToString(),
                Subject = t.Subject,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt,
                ResolvedAt = t.ResolvedAt
            };
        }

        private async Task<SupportTicketDto> MapWithMessagesAsync(
            SupportTicket ticket,
            IEnumerable<SupportMessage> messages)
        {
            var ordered = messages.OrderBy(m => m.CreatedAt).ToList();
            var senderIds = ordered.Select(m => m.SenderUserId).Distinct().ToList();

            var names = await _context.ApplicationUsers
                .AsNoTracking()
                .Where(u => senderIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName);

            var dto = MapTicket(ticket);
            dto.Messages = ordered.Select(m => new SupportMessageDto
            {
                Id = m.Id,
                TicketId = m.TicketId,
                SenderUserId = m.SenderUserId,
                SenderName = names.TryGetValue(m.SenderUserId, out var name)
                    ? name
                    : string.Empty,
                Body = m.Body,
                CreatedAt = m.CreatedAt
            }).ToList();

            dto.Attachments = ticket.Attachments
    .OrderBy(a => a.CreatedAt)
    .Select(a => new SupportAttachmentDto
    {
        Id = a.Id,
        TicketId = a.TicketId,
        MessageId = a.MessageId,
        FileName = a.FileName,
        StoragePath = a.StoragePath,
        ContentType = a.ContentType,
        SizeBytes = a.SizeBytes,
        UploadedByUserId = a.UploadedByUserId,
        CreatedAt = a.CreatedAt
    })
    .ToList();
            return dto;
        }
    }

}



