using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Notifications;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations.Notifications
{
    public class NotificationDeliveryConfiguration
        : IEntityTypeConfiguration<NotificationDelivery>
    {
        public void Configure(EntityTypeBuilder<NotificationDelivery> b)
        {
            b.Property(x => x.ToAddress).IsRequired().HasMaxLength(256);
            b.Property(x => x.Subject).IsRequired().HasMaxLength(300);
            b.Property(x => x.Body).IsRequired();
            b.Property(x => x.TemplateKey).IsRequired().HasMaxLength(100);
            b.Property(x => x.LastError).HasMaxLength(1000);

            // An email may exist without an in-app notification (NotificationId is nullable).
            b.HasOne(x => x.Notification).WithMany()
                .HasForeignKey(x => x.NotificationId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);

            b.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            // No duplicate email for the same notification, channel and template.
            // A retry updates the same row instead of creating a new one.
            b.HasIndex(x => new { x.NotificationId, x.Channel, x.TemplateKey })
                .IsUnique()
                .HasFilter("[NotificationId] IS NOT NULL");

            // The worker looks for pending rows that are due.
            b.HasIndex(x => new { x.Status, x.NextAttemptAt });

            b.ToTable(t => t.HasCheckConstraint("CK_NotificationDelivery_AttemptCount",
                "[AttemptCount] >= 0"));
        }
    }
}
