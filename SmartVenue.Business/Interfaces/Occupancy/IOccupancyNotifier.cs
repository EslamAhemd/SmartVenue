using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Occupancy
{
    public interface IOccupancyNotifier
    {
        Task PublishAsync(int venueId, CancellationToken ct = default);
    }
}