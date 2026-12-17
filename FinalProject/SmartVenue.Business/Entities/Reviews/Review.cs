using SmartVenue.Business.Common;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Reviews
{
    public class Review : BaseEntity
    {
        public int VenueId { get; set; }
        public Venue Venue { get; set; } = null!;

        public int CustomerId { get; set; }
        public ApplicationUser Customer { get; set; } = null!;

        public int VisitId { get; set; }
        public Visit Visit { get; set; } = null!;

        /// <summary>1 to 5.</summary>
        public int Rating { get; set; }
        public string? Comment { get; set; }

        public ReviewStatus Status { get; set; } = ReviewStatus.Published;

        public int? ModeratedByUserId { get; set; }

        public ICollection<ReviewReport> Reports { get; set; } = new List<ReviewReport>();
    }
}
