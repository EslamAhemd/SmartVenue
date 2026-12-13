using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace SmartVenue.Business.Services.Notifications
{
    public static class EmailTemplates
    {
        public static string GetKey(NotificationType type) => type switch
        {
            NotificationType.BookingConfirmed => "booking-confirmed",
            NotificationType.BookingCancelled => "booking-cancelled",
            NotificationType.WaitingListOffer => "waiting-list-offer",
            NotificationType.PaymentConfirmed => "payment-confirmed",
            NotificationType.SupportReply => "support-reply",
            NotificationType.RefundSucceeded => "refund-succeeded",
            NotificationType.RefundFailed => "refund-failed",
            NotificationType.PaymentFailed => "payment-failed",
            _ => "general"
        };

        public static string BuildBody(string title, string message, string? link)
        {
            var body =
                "<div style=\"font-family:Arial,sans-serif;max-width:520px;margin:0 auto;padding:24px\">" +
                $"<h2 style=\"color:#0F172A\">{WebUtility.HtmlEncode(title)}</h2>" +
                $"<p style=\"color:#475569;line-height:1.6\">{WebUtility.HtmlEncode(message)}</p>";

            if (Uri.TryCreate(link, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                body += $"<p><a href=\"{WebUtility.HtmlEncode(uri.ToString())}\" " +
                        "style=\"background:#3341C4;color:#fff;padding:10px 20px;" +
                        "border-radius:10px;text-decoration:none\">Open in SmartVenue</a></p>";
            }

            return body + "</div>";
        }
    }
}
