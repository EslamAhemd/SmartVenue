using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Venues;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Ticketing
{
    public class OccupancyAdjustment : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int? VisitId { get; set; }
        public Visit? Visit { get; set; }

        public int AdjustedByUserId { get; set; }

        public int Delta { get; set; }
        public int PreviousCount { get; set; }
        public int NewCount { get; set; }

        /// <summary>Required.</summary>
        public string Reason { get; set; } = string.Empty;
    }
}
