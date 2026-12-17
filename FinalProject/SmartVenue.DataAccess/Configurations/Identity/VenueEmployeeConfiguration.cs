using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Identity;

namespace SmartVenue.DataAccess.Configurations.Identity
{
    public class VenueEmployeeConfiguration : IEntityTypeConfiguration<VenueEmployee>
    {
        public void Configure(EntityTypeBuilder<VenueEmployee> b)
        {
            b.HasOne(x => x.User).WithMany(u => u.VenueEmployments).HasForeignKey(x => x.UserId);
            b.HasOne(x => x.Venue).WithMany(v => v.Employees).HasForeignKey(x => x.VenueId);
            b.HasIndex(x => new { x.UserId, x.VenueId }).IsUnique();
            b.Property(x => x.CanConfirmCashPayments)
                     .HasDefaultValue(false);
        }
    }
}
