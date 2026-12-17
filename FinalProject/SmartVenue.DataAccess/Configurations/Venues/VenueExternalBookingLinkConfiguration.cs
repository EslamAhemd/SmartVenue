using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueExternalBookingLinkConfiguration : IEntityTypeConfiguration<VenueExternalBookingLink>
    {
        public void Configure(EntityTypeBuilder<VenueExternalBookingLink> b)
        {
            b.Property(x => x.Url).IsRequired().HasMaxLength(500);
            b.Property(x => x.Label).HasMaxLength(100);

            b.HasOne(x => x.Venue).WithMany(v => v.ExternalBookingLinks).HasForeignKey(x => x.VenueId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>()
                .WithMany().HasForeignKey(x => x.VerifiedByUserId);

            b.HasIndex(x => new { x.VenueId, x.IsActive });
        }
    }
}
