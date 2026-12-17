using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Reviews;

namespace SmartVenue.DataAccess.Configurations.Reviews
{
    public class ReviewReportConfiguration : IEntityTypeConfiguration<ReviewReport>
    {
        public void Configure(EntityTypeBuilder<ReviewReport> b)
        {
            b.Property(x => x.Reason).IsRequired().HasMaxLength(100);
            b.Property(x => x.Details).HasMaxLength(1000);
            b.Property(x => x.ResolutionNote).HasMaxLength(1000);

            b.HasOne(x => x.Review).WithMany(r => r.Reports).HasForeignKey(x => x.ReviewId);
            b.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.ResolvedByUserId);

            b.HasIndex(x => new { x.ReviewId, x.ReporterId }).IsUnique();
            b.HasIndex(x => x.Status);
        }
    }
}
