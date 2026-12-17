using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Web.Extensions;

namespace SmartVenue.Web.Controllers.Administration
{
    [ApiController]
    [Route("api/admin/users")]
    [Authorize(Policy = Policies.Admin)]
    [AutoValidateAntiforgeryToken]
    public sealed class UserManagementController : AdminControllerBase
    {
        private readonly IUserManagementService _users;

        public UserManagementController(IUserManagementService users) => _users = users;

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] UserListFilterDto filter, CancellationToken ct)
            => Ok(await _users.GetAllUsersAsync(filter, ct));

        [HttpPut("{id:int}/profile")]
        public async Task<IActionResult> UpdateProfile(int id, [FromBody] UpdateUserProfileDto dto, CancellationToken ct)
            => ToResult(await _users.UpdateUserProfileAsync(id, dto, ct));

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateUserStatusDto dto, CancellationToken ct)
            => ToResult(await _users.UpdateUserStatusAsync(id, dto, ct));
    }
}
