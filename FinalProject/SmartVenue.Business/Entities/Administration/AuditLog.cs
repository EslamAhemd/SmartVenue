using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Administration
{
    public class AuditLog
    {
        public long Id { get; set; }

        /// <summary>Null for system-triggered actions.</summary>
        public int? ActorUserId { get; set; }

        public string Action { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public string? EntityId { get; set; }

        public int? VenueId { get; set; }

        /// <summary>JSON.</summary>
        public string? OldValues { get; set; }
        /// <summary>JSON.</summary>
        public string? NewValues { get; set; }

        public string? IpAddress { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
