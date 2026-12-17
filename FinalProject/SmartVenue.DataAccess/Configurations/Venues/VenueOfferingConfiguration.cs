using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueOfferingConfiguration : IEntityTypeConfiguration<VenueOffering>
    {
        public void Configure(EntityTypeBuilder<VenueOffering> builder)
        {
            builder.HasKey(o => o.Id);

            builder.Property(o => o.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(o => o.Description)
                .HasMaxLength(500);

            builder.Property(o => o.BasePrice)
                .HasPrecision(18, 2);

            builder.HasOne(o => o.Venue)
                .WithMany(v => v.Offerings)
                .HasForeignKey(o => o.VenueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
