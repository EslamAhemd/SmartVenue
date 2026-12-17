using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Administration
{
    [ApiController]
    [Route("api/platform")]
    [Authorize(Policy = Policies.Admin)]
    [AutoValidateAntiforgeryToken]
    public sealed class PlatformAdminController : AdminControllerBase
    {
        private readonly IPlatformAdminService _admin;

        public PlatformAdminController(IPlatformAdminService admin) => _admin = admin;

        [HttpGet("statistics")]
        public async Task<IActionResult> Statistics(CancellationToken ct)
            => Ok(await _admin.GetPlatformStatisticsAsync(ct));

        [HttpGet("venues")]
        public async Task<IActionResult> Venues([FromQuery] PlatformVenueFilterDto filter, CancellationToken ct)
            => Ok(await _admin.GetAllPlatformVenuesAsync(filter, ct));

        [HttpGet("users")]
        public async Task<IActionResult> Users([FromQuery] UserListFilterDto filter, CancellationToken ct)
            => Ok(await _admin.GetAllPlatformUsersAsync(filter, ct));

        // ---------- settings ----------

        [HttpGet("settings")]
        public async Task<IActionResult> Settings(CancellationToken ct)
            => Ok(await _admin.GetPlatformSettingsAsync(ct));

        [HttpPut("settings/{key}")]
        public async Task<IActionResult> UpdateSetting(string key, [FromBody] UpdatePlatformSettingDto dto, CancellationToken ct)
            => ToResult(await _admin.UpdatePlatformSettingAsync(key, dto.Value, ct));

        // ---------- reported reviews (waits for Member 4) ----------

        [HttpGet("reported-reviews")]
        public Task<IActionResult> ReportedReviews([FromQuery] ReportStatus? status, CancellationToken ct)
            => NotReadyAsync(async () => Ok(await _admin.GetReportedReviewsAsync(status, ct)));

        [HttpPost("reported-reviews/{reportId:int}/resolve")]
        public Task<IActionResult> ResolveReport(int reportId, [FromBody] ResolveReviewReportDto dto, CancellationToken ct)
            => NotReadyAsync(async () => ToResult(await _admin.ResolveReviewReportAsync(reportId, dto, ct)));
    }
}
