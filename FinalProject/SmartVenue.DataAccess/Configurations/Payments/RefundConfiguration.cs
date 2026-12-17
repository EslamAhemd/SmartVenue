using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Payments;

namespace SmartVenue.DataAccess.Configurations.Payments
{
    public class RefundConfiguration : IEntityTypeConfiguration<Refund>
    {
        public void Configure(EntityTypeBuilder<Refund> b)
        {
            b.Property(x => x.RefundCode).IsRequired().HasMaxLength(40);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.PolicyApplied).IsRequired().HasColumnType("nvarchar(max)");
            b.Property(x => x.ExternalReference).HasMaxLength(100);
            b.Property(x => x.FailureReason).HasMaxLength(1000);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.PaymentTransaction)
                .WithMany(p => p.Refunds)
                .HasForeignKey(x => x.PaymentTransactionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.Booking)
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.CustomerSubscription)
                .WithMany()
                .HasForeignKey(x => x.CustomerSubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => x.RefundCode).IsUnique();
            b.HasIndex(x => x.PaymentTransactionId);

            b.ToTable(t => t.HasCheckConstraint(
                "CK_Refund_Amount_Positive",
                "[Amount] > 0"));
        }
    }
}