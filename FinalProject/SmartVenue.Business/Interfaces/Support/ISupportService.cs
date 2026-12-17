using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.DTOs.Support;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.Interfaces.Support
{
    public interface ISupportService
    {
        Task<SupportTicketDto> CreateSupportTicketAsync(
            CreateSupportTicketDto dto);

        Task<SupportTicketDto?> GetSupportTicketByIdAsync(
            int ticketId);

        Task<List<SupportTicketDto>> GetUserSupportTicketsAsync();

        Task<List<SupportTicketDto>> GetSupportInboxAsync(
            int? venueId = null);

        Task<SupportMessageDto> ReplyToSupportTicketAsync(
            int ticketId,
            string body);

        Task<bool> AssignSupportTicketAsync(
            int ticketId,
            int assigneeUserId);

        Task<bool> ChangeSupportTicketStatusAsync(
            int ticketId,
            SupportTicketStatus status);

        Task<int> AddSupportAttachmentAsync(
            int ticketId,
            int? messageId,
            string fileName,
            string storagePath,
            string contentType,
            long sizeBytes);

        Task<List<SupportContactChannelDto>> GetSupportContactChannelsAsync(
            int? venueId);

        Task<SupportContactChannelDto> SaveSupportContactChannelAsync(
            SupportContactChannelDto dto);
    }
}