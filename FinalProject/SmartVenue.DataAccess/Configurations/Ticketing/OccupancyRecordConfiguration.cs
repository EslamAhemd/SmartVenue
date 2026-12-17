
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class OccupancyRecordConfiguration : IEntityTypeConfiguration<OccupancyRecord>
    {
        public void Configure(EntityTypeBuilder<OccupancyRecord> b)
        {
            b.HasOne(x => x.Venue)
                .WithMany(v => v.OccupancyRecords)
                .HasForeignKey(x => x.VenueId);

            b.HasIndex(x => new { x.VenueId, x.RecordedAt });

            // Link OccupancyRecord to Visit using the existing VisitId FK.
            b.HasOne(x => x.Visit)
                .WithMany()
                .HasForeignKey(x => x.VisitId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
