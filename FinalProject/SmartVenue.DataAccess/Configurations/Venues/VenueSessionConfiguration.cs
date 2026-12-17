using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueSessionConfiguration : IEntityTypeConfiguration<VenueSession>
    {
        public void Configure(EntityTypeBuilder<VenueSession> builder)
        {
            builder.HasKey(s => s.Id);

            builder.Property(s => s.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasOne(s => s.Venue)
                .WithMany(v => v.Sessions)
                .HasForeignKey(s => s.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(s => s.VenueOffering)
                .WithMany(o => o.Sessions)
                .HasForeignKey(s => s.VenueOfferingId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
