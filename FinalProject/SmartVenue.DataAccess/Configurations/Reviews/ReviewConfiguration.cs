using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Reviews;

namespace SmartVenue.DataAccess.Configurations.Reviews
{
    public class ReviewConfiguration : IEntityTypeConfiguration<Review>
    {
        public void Configure(EntityTypeBuilder<Review> b)
        {
            b.Property(x => x.Comment).HasMaxLength(2000);

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            b.HasOne(x => x.Visit).WithMany().HasForeignKey(x => x.VisitId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.ModeratedByUserId);

            b.HasIndex(x => x.VisitId).IsUnique();

            // One non-removed review per (customer, venue). ReviewStatus: Removed = 2.
            b.HasIndex(x => new { x.CustomerId, x.VenueId })
                .IsUnique()
                .HasDatabaseName("UX_Review_OneActivePerCustomerVenue")
                .HasFilter("[Status] <> 2");

            b.HasIndex(x => new { x.VenueId, x.Status });

            b.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] >= 1 AND [Rating] <= 5"));
        }
    }
}
