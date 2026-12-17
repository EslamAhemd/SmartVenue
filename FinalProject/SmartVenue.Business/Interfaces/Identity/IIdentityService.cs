using SmartVenue.Business.DTOs.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Identity
{
    public interface IIdentityService
    {
        /// <summary>Creates a Customer account. Other roles are granted by the platform (e.g. on join-request approval).</summary>
        Task<AuthResultDto> RegisterUserAsync(RegisterUserDto dto, CancellationToken ct = default);

        /// <summary>Validates credentials and signs the user in (cookie).</summary>
        Task<AuthResultDto> LoginAsync(LoginDto dto, CancellationToken ct = default);

        Task LogoutAsync();

        Task<UserDto?> GetUserByIdAsync(int userId, CancellationToken ct = default);

        /// <summary>Used by Member 5's onboarding flow: adds a role to an existing user.</summary>
        Task<AuthResultDto> AssignRoleAsync(int userId, string role, CancellationToken ct = default);
    }
}
