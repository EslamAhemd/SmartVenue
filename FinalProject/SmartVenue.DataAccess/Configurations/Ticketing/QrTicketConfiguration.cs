using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class QrTicketConfiguration : IEntityTypeConfiguration<QrTicket>
    {
        public void Configure(EntityTypeBuilder<QrTicket> b)
        {
            b.Property(x => x.TicketCodeHash).IsRequired().HasMaxLength(128);

            // One QR per booking (V2: BookingId is nullable, so the unique index is filtered).
            b.HasOne(x => x.Booking).WithOne(x => x.QrTicket)
                .HasForeignKey<QrTicket>(x => x.BookingId)
                .IsRequired(false);
            b.HasIndex(x => x.BookingId)
                .IsUnique()
                .HasFilter("[BookingId] IS NOT NULL");

            // One QR per subscription.
            b.HasOne(x => x.CustomerSubscription).WithOne(x => x.QrTicket)
                .HasForeignKey<QrTicket>(x => x.CustomerSubscriptionId)
                .IsRequired(false);
            b.HasIndex(x => x.CustomerSubscriptionId)
                .IsUnique()
                .HasFilter("[CustomerSubscriptionId] IS NOT NULL");

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);

            b.HasIndex(x => x.TicketCodeHash).IsUnique();

            // TicketType: Booking = 0, Subscription = 1, WalkIn = 2.
            // Exactly one source: subscription tickets point to a subscription, the others to a booking.
            b.ToTable(t => t.HasCheckConstraint("CK_QrTicket_OneSource",
                "([TicketType] = 1 AND [CustomerSubscriptionId] IS NOT NULL AND [BookingId] IS NULL) OR " +
                "([TicketType] <> 1 AND [BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL)"));
        }
    }
}
