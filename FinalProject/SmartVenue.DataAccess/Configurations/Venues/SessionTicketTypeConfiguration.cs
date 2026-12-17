using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class SessionTicketTypeConfiguration : IEntityTypeConfiguration<SessionTicketType>
    {
        public void Configure(EntityTypeBuilder<SessionTicketType> builder)
        {
            builder.HasKey(t => t.Id);

            builder.Property(t => t.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(t => t.Price)
                .HasPrecision(18, 2);

            builder.HasOne(t => t.VenueSession)
                .WithMany(s => s.TicketTypes)
                .HasForeignKey(t => t.VenueSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
