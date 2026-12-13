using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Common
{
    public class EmailSettings
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FromAddress { get; set; } = string.Empty;
        public string FromName { get; set; } = "SmartVenue";
        public string PublicBaseUrl { get; set; } = string.Empty;
    }
}
