using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Payments;

namespace SmartVenue.DataAccess.Configurations.Payments
{
    public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
    {
        public void Configure(EntityTypeBuilder<PaymentTransaction> b)
        {
            b.Property(x => x.PaymentCode).IsRequired().HasMaxLength(40);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            b.Property(x => x.ExternalReference).HasMaxLength(100);
            b.Property(x => x.GatewayName).HasMaxLength(50);
            b.Property(x => x.CheckoutUrl).HasMaxLength(2048);
            b.Property(x => x.FailureReason).HasMaxLength(1000);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.Booking).WithMany(bk => bk.Payments).HasForeignKey(x => x.BookingId);
            b.HasOne(x => x.CustomerSubscription).WithMany(s => s.Payments).HasForeignKey(x => x.CustomerSubscriptionId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.ConfirmedByUserId);

            b.HasIndex(x => x.ExternalReference)
                .IsUnique()
                .HasFilter("[ExternalReference] IS NOT NULL");
            b.HasIndex(x => x.PaymentCode).IsUnique();
            b.HasIndex(x => new { x.VenueId, x.Status, x.PaidAt });

            // A payment belongs to a booking OR a subscription, never both and never neither.
            b.ToTable(t => t.HasCheckConstraint("CK_Payment_OneTarget",
                "([BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL) OR " +
                "([BookingId] IS NULL AND [CustomerSubscriptionId] IS NOT NULL)"));
        }
    }
}
