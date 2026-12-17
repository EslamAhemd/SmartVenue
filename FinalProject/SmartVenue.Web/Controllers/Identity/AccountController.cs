using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartVenue.Business.Interfaces.Identity;
using System.Security.Claims;

namespace SmartVenue.Web.Controllers.Identity
{
    [Authorize]
    public class AccountController : Controller
    {
        private readonly IIdentityService _identity;

        public AccountController(IIdentityService identity) => _identity = identity;

        public async Task<IActionResult> Profile()
        {
            var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _identity.GetUserByIdAsync(id);
            return user is null ? NotFound() : View(user);
        }
    }
}
