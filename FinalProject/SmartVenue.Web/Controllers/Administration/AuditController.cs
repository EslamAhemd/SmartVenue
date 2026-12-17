using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Administration
{
    /// <summary>Read-only. Audit rows are written by services through IAuditService, never through the API.</summary>
    [ApiController]
    [Route("api/platform/audit-logs")]
    [Authorize(Policy = Policies.Admin)]
    public sealed class AuditController : AdminControllerBase
    {
        private readonly IAuditService _audit;

        public AuditController(IAuditService audit) => _audit = audit;

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] AuditLogFilterDto filter, CancellationToken ct)
            => Ok(await _audit.GetAuditLogsAsync(filter, ct));
    }
}
