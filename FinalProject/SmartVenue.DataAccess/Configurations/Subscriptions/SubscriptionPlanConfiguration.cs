using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Subscriptions;

namespace SmartVenue.DataAccess.Configurations.Subscriptions
{
    public class SubscriptionPlanConfiguration : IEntityTypeConfiguration<SubscriptionPlan>
    {
        public void Configure(EntityTypeBuilder<SubscriptionPlan> b)
        {
            b.Property(x => x.Name).IsRequired().HasMaxLength(150);
            b.Property(x => x.Description).HasMaxLength(1000);
            b.Property(x => x.Price).HasPrecision(18, 2);

            b.HasOne(x => x.Venue).WithMany(v => v.SubscriptionPlans).HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.VenueOffering).WithMany().HasForeignKey(x => x.VenueOfferingId);

            b.HasIndex(x => new { x.VenueId, x.IsActive });

            // SubscriptionPlanType: Monthly = 0 (needs DurationDays), VisitPack = 1 (needs TotalUses).
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_SubscriptionPlan_TypeFields",
                    "([PlanType] = 0 AND [DurationDays] IS NOT NULL AND [DurationDays] > 0) OR " +
                    "([PlanType] = 1 AND [TotalUses] IS NOT NULL AND [TotalUses] > 0)");
                t.HasCheckConstraint("CK_SubscriptionPlan_Price", "[Price] >= 0");
            });
        }
    }
}
