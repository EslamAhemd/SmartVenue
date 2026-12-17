using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.WaitingList;

namespace SmartVenue.DataAccess.Configurations.WaitingList
{
    public class WaitingListEntryConfiguration : IEntityTypeConfiguration<WaitingListEntry>
    {
        public void Configure(EntityTypeBuilder<WaitingListEntry> b)
        {
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.SessionOccurrence).WithMany().HasForeignKey(x => x.SessionOccurrenceId);
            b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            b.HasOne(x => x.HeldBooking).WithMany().HasForeignKey(x => x.HeldBookingId);

            // One active request per (occurrence, customer). WaitingListStatus: Waiting = 0, Notified = 1.
            b.HasIndex(x => new { x.SessionOccurrenceId, x.CustomerId })
                .IsUnique()
                .HasDatabaseName("UX_WaitingList_OneActivePerCustomer")
                .HasFilter("[Status] IN (0, 1)");

            // Queue order lookup.
            b.HasIndex(x => new { x.SessionOccurrenceId, x.Status, x.CreatedAt });

            b.ToTable(t => t.HasCheckConstraint("CK_WaitingList_PartySize", "[PartySize] > 0"));
        }
    }
}
