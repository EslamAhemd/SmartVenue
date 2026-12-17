using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Subscriptions;

namespace SmartVenue.DataAccess.Configurations.Subscriptions
{
    public class CustomerSubscriptionConfiguration : IEntityTypeConfiguration<CustomerSubscription>
    {
        public void Configure(EntityTypeBuilder<CustomerSubscription> b)
        {
            b.Property(x => x.PricePaid).HasPrecision(18, 2);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.Plan).WithMany(p => p.Subscriptions).HasForeignKey(x => x.PlanId);
            b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);

            b.HasIndex(x => new { x.CustomerId, x.VenueId, x.Status });
        }
    }
}
