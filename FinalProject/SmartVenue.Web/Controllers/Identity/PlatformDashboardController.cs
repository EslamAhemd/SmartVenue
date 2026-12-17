using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Interfaces.Identity;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Identity
{
    [ApiController]
    [Route("api/platform/dashboard")]
    [Authorize(Policy = Policies.Admin)]
    public sealed class PlatformDashboardController : ControllerBase
    {
        private readonly IPlatformDashboardService _dashboard;

        public PlatformDashboardController(IPlatformDashboardService dashboard) => _dashboard = dashboard;

        [HttpGet]
        public async Task<ActionResult<PlatformDashboardDto>> Get(CancellationToken ct)
            => Ok(await _dashboard.GetPlatformDashboardAsync(ct));
    }
}
