using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenuePolicyConfiguration : IEntityTypeConfiguration<VenuePolicy>
    {
        public void Configure(EntityTypeBuilder<VenuePolicy> builder)
        {
            builder.HasKey(p => p.VenueId);

            builder.Property(p => p.VenueId)
                .ValueGeneratedNever();

            builder.Property(p => p.RefundPolicyType)
                .HasDefaultValue(SmartVenue.Business.Enums.RefundPolicyType.None);

            builder.Property(p => p.PartialRefundPercent)
                .HasPrecision(5, 2);

            builder.ToTable(t =>
            {
                t.HasCheckConstraint("CK_VenuePolicies_FullRefundCutoffMinutes_NonNegative",
                    "[FullRefundCutoffMinutes] IS NULL OR [FullRefundCutoffMinutes] >= 0");
                t.HasCheckConstraint("CK_VenuePolicies_PartialRefundPercent_Range",
                    "[PartialRefundPercent] IS NULL OR ([PartialRefundPercent] >= 0 AND [PartialRefundPercent] <= 100)");
            });

            builder.HasOne(p => p.Venue)
                .WithOne(v => v.Policy)
                .HasForeignKey<VenuePolicy>(p => p.VenueId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
