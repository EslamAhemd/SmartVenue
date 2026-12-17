using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class OccupancyAdjustmentConfiguration : IEntityTypeConfiguration<OccupancyAdjustment>
    {
        public void Configure(EntityTypeBuilder<OccupancyAdjustment> b)
        {
            b.Property(x => x.Reason).IsRequired().HasMaxLength(500);

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.Visit).WithMany().HasForeignKey(x => x.VisitId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.AdjustedByUserId);

            b.HasIndex(x => new { x.VenueId, x.CreatedAt });
        }
    }
}
