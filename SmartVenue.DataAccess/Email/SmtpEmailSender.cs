using MailKit.Security;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using MailKit;
using SmartVenue.Business.Common;
using SmartVenue.Business.DTOs.Notifications;
using SmartVenue.Business.Interfaces.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Email
{
    public class SmtpEmailSender : IEmailSender
    {
        private readonly EmailSettings _settings;

        public SmtpEmailSender(IOptions<EmailSettings> options)
        {
            _settings = options.Value;
        }

        public async Task SendAsync(EmailMessageDto message)
        {
            ArgumentNullException.ThrowIfNull(message);

            if (string.IsNullOrWhiteSpace(_settings.Host) ||
                string.IsNullOrWhiteSpace(_settings.FromAddress))
                throw new InvalidOperationException(
                    "Email settings are not configured.");

            var mime = new MimeMessage();
            mime.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
            mime.To.Add(MailboxAddress.Parse(message.ToAddress));
            mime.Subject = message.Subject;
            mime.Body = new BodyBuilder { HtmlBody = message.Body }.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(
                _settings.Host, _settings.Port, SecureSocketOptions.Auto);

            if (!string.IsNullOrWhiteSpace(_settings.Username))
                await client.AuthenticateAsync(_settings.Username, _settings.Password);

            await client.SendAsync(mime);
            await client.DisconnectAsync(true);
        }
    }
}
