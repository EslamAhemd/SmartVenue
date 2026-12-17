using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Administration;

namespace SmartVenue.DataAccess.Configurations.Administration
{
    public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> b)
        {
            b.Property(x => x.Action).IsRequired().HasMaxLength(100);
            b.Property(x => x.EntityType).IsRequired().HasMaxLength(100);
            b.Property(x => x.EntityId).HasMaxLength(100);
            b.Property(x => x.IpAddress).HasMaxLength(45);
            // OldValues / NewValues: nvarchar(max) (JSON text).

            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId);
            b.HasOne<SmartVenue.Business.Entities.Venues.Venue>().WithMany().HasForeignKey(x => x.VenueId);

            b.HasIndex(x => x.CreatedAt);
            b.HasIndex(x => new { x.ActorUserId, x.CreatedAt });
            b.HasIndex(x => new { x.EntityType, x.EntityId });
            b.HasIndex(x => new { x.VenueId, x.CreatedAt });
            b.HasIndex(x => x.Action);
        }
    }

    public class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
    {
        public void Configure(EntityTypeBuilder<PlatformSetting> b)
        {
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.Value).IsRequired().HasMaxLength(1000);
            b.Property(x => x.ValueType).IsRequired().HasMaxLength(30);
            b.Property(x => x.Description).HasMaxLength(500);

            b.HasOne<SmartVenue.Business.Entities.Identity.ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedByUserId);
        }
    }
}
