using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartVenue.Business.Entities.Venues;

namespace SmartVenue.DataAccess.Configurations.Venues
{
    public class VenueOperatingHourConfiguration : IEntityTypeConfiguration<VenueOperatingHour>
    {
        public void Configure(EntityTypeBuilder<VenueOperatingHour> b)
        {
            b.HasOne(x => x.Venue).WithMany(v => v.OperatingHours).HasForeignKey(x => x.VenueId);
            b.HasIndex(x => new { x.VenueId, x.DayOfWeek }).IsUnique();
        }
    }
}
