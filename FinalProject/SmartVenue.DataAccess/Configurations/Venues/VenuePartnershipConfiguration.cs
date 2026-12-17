using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenuePartnershipConfiguration : IEntityTypeConfiguration<VenuePartnership>
    {
        public void Configure(EntityTypeBuilder<VenuePartnership> b)
        {
            b.Property(x => x.CommissionPercent).HasPrecision(5, 2);
            b.Property(x => x.ServiceFee).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(1000);

            b.HasOne(x => x.Venue).WithOne(v => v.Partnership).HasForeignKey<VenuePartnership>(x => x.VenueId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>()
                .WithMany().HasForeignKey(x => x.ManagedByUserId);

            b.HasIndex(x => x.VenueId).IsUnique();

            b.ToTable(t => t.HasCheckConstraint("CK_VenuePartnership_Commission",
                "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100"));
        }
    }
}
