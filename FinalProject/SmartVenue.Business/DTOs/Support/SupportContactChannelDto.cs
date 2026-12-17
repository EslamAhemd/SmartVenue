using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.Support
{
    public class SupportContactChannelDto
    {
        public int Id { get; set; }
        public int? VenueId { get; set; }

        public ContactChannelType ChannelType { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Purpose { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }
}
