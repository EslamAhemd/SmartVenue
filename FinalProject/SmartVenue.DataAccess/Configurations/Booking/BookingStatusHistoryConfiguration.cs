using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.BookingEntities;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.DataAccess.Configurations.Booking
{
    public class BookingStatusHistoryConfiguration : IEntityTypeConfiguration<BookingStatusHistory>
    {
        public void Configure(EntityTypeBuilder<BookingStatusHistory> b)
        {
            b.Property(x => x.Reason).HasMaxLength(500);
            b.HasOne(x => x.Booking).WithMany(x => x.StatusHistory).HasForeignKey(x => x.BookingId);
        }
    }
}
