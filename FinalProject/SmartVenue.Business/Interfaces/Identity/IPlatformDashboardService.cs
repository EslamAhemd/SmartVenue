using SmartVenue.Business.DTOs.Administration;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Identity
{
    public interface IPlatformDashboardService
    {
        Task<PlatformDashboardDto> GetPlatformDashboardAsync(CancellationToken ct = default);
    }

}
