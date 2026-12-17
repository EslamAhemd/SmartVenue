using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Support
{
    public class SupportContactChannel : BaseEntity
    {
        public int? VenueId { get; set; }
        public Venue? Venue { get; set; }

        public ContactChannelType ChannelType { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? Purpose { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
