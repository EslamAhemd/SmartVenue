using SmartVenue.Business.DTOs.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Notifications
{
    public interface IEmailSender
    {
        Task SendAsync(EmailMessageDto message);
    }
}
