using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Support;

namespace SmartVenue.DataAccess.Configurations.Support
{
    public class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
    {
        public void Configure(EntityTypeBuilder<SupportTicket> b)
        {
            b.Property(x => x.TicketCode).IsRequired().HasMaxLength(30);
            b.Property(x => x.Subject).IsRequired().HasMaxLength(200);

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            b.HasOne(x => x.RelatedBooking).WithMany().HasForeignKey(x => x.RelatedBookingId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToUserId);

            b.HasIndex(x => x.TicketCode).IsUnique();
            b.HasIndex(x => new { x.VenueId, x.Status });
            b.HasIndex(x => new { x.RoutedTo, x.Status });
        }
    }

    public class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
    {
        public void Configure(EntityTypeBuilder<SupportMessage> b)
        {
            b.Property(x => x.Body).IsRequired().HasMaxLength(4000);

            b.HasOne(x => x.Ticket).WithMany(t => t.Messages).HasForeignKey(x => x.TicketId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.SenderUserId);

            b.HasIndex(x => new { x.TicketId, x.CreatedAt });
        }
    }

    public class SupportAttachmentConfiguration : IEntityTypeConfiguration<SupportAttachment>
    {
        public void Configure(EntityTypeBuilder<SupportAttachment> b)
        {
            b.Property(x => x.FileName).IsRequired().HasMaxLength(255);
            b.Property(x => x.StoragePath).IsRequired().HasMaxLength(500);
            b.Property(x => x.ContentType).IsRequired().HasMaxLength(100);

            b.HasOne(x => x.Ticket).WithMany(t => t.Attachments).HasForeignKey(x => x.TicketId);
            b.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId);
            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.UploadedByUserId);
        }
    }

    public class SupportContactChannelConfiguration : IEntityTypeConfiguration<SupportContactChannel>
    {
        public void Configure(EntityTypeBuilder<SupportContactChannel> b)
        {
            b.Property(x => x.Url).IsRequired().HasMaxLength(500);
            b.Property(x => x.Purpose).HasMaxLength(200);

            b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId);
            b.HasIndex(x => new { x.VenueId, x.IsActive });
        }
    }
}
