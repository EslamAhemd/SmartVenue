using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Payments;

namespace SmartVenue.DataAccess.Configurations.Payments
{
    public class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
    {
        public void Configure(EntityTypeBuilder<PaymentWebhookEvent> b)
        {
            b.Property(x => x.Provider).IsRequired().HasMaxLength(40);
            b.Property(x => x.EventId).IsRequired().HasMaxLength(200);
            b.Property(x => x.EventType).IsRequired().HasMaxLength(100);
            b.Property(x => x.PayloadHash).IsRequired().HasMaxLength(128);

            b.HasOne(x => x.PaymentTransaction)
                .WithMany()
                .HasForeignKey(x => x.PaymentTransactionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.Provider, x.EventId }).IsUnique();
            b.HasIndex(x => new { x.Status, x.ReceivedAt });
        }
    }
}