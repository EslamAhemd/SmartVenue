using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Ticketing;

namespace SmartVenue.DataAccess.Configurations.Ticketing
{
    public class VisitConfiguration : IEntityTypeConfiguration<Visit>
    {
        public void Configure(EntityTypeBuilder<Visit> b)
        {
            // QR Ticket relationship
            b.HasOne(x => x.QrTicket)
                .WithMany(t => t.Visits)
                .HasForeignKey(x => x.QrTicketId)
                .OnDelete(DeleteBehavior.Restrict);

            // Booking relationship (V2: optional - subscription visits have no booking)
            b.HasOne(x => x.Booking)
                .WithMany(x => x.Visits)
                .HasForeignKey(x => x.BookingId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // Venue relationship
            b.HasOne(x => x.Venue)
                .WithMany(v => v.Visits)
                .HasForeignKey(x => x.VenueId)
                .OnDelete(DeleteBehavior.Restrict);

            // Session occurrence relationship (V2: optional)
            b.HasOne(x => x.SessionOccurrence)
                .WithMany(o => o.Visits)
                .HasForeignKey(x => x.SessionOccurrenceId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // Subscription relationship (V2)
            b.HasOne(x => x.CustomerSubscription)
                .WithMany(s => s.Visits)
                .HasForeignKey(x => x.CustomerSubscriptionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // Employee who performed check-in
            b.HasOne(x => x.CheckedInByEmployee)
                .WithMany()
                .HasForeignKey(x => x.CheckedInByEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Employee who performed check-out
            b.HasOne(x => x.CheckedOutByEmployee)
                .WithMany()
                .HasForeignKey(x => x.CheckedOutByEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // At most one open visit per ticket (V2: was per booking in V1; a subscription ticket has no booking).
            // VisitStatus.InProgress = 0.
            b.HasIndex(x => x.QrTicketId)
                .IsUnique()
                .HasDatabaseName("UX_Visit_OneOpenPerTicket")
                .HasFilter("[Status] = 0");

            // Index for venue occupancy queries.
            b.HasIndex(x => new { x.VenueId, x.Status });

            // A visit comes from a booking or from a subscription.
            b.ToTable(t => t.HasCheckConstraint("CK_Visit_HasSource",

            "([BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL) OR " +
            "([BookingId] IS NULL AND [CustomerSubscriptionId] IS NOT NULL)"));
        }
    }
}
