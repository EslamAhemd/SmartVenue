using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class SessionOccurrenceConfiguration : IEntityTypeConfiguration<SessionOccurrence>
    {
        public void Configure(EntityTypeBuilder<SessionOccurrence> builder)
        {
            builder.HasKey(o => o.Id);

            builder.HasOne(o => o.Venue)
                .WithMany(v => v.Occurrences)
                .HasForeignKey(o => o.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(o => o.VenueSession)
                .WithMany(s => s.Occurrences)
                .HasForeignKey(o => o.VenueSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(o => new { o.VenueSessionId, o.StartAt })
                .IsUnique();

            builder.Property(o => o.RowVersion)
                .IsRowVersion();
        }
    }
}
