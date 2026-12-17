using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueImageConfiguration : IEntityTypeConfiguration<VenueImage>
    {
        public void Configure(EntityTypeBuilder<VenueImage> builder)
        {
            builder.HasKey(i => i.Id);

            builder.Property(i => i.Url)
                .IsRequired()
                .HasMaxLength(1000);

            builder.HasOne(i => i.Venue)
                .WithMany(v => v.Images)
                .HasForeignKey(i => i.VenueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
