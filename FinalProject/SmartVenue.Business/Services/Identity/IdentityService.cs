using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Identity;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Identity
{
    public class IdentityService : IIdentityService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public IdentityService(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public async Task<AuthResultDto> RegisterUserAsync(RegisterUserDto dto, CancellationToken ct = default)
        {
            var email = dto.Email.Trim();

            if (await _userManager.FindByEmailAsync(email) is not null)
                return AuthResultDto.Failure("This email is already registered.");

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = dto.FullName.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(dto.PhoneNumber) ? null : dto.PhoneNumber.Trim(),
                IsActive = true
            };

            var create = await _userManager.CreateAsync(user, dto.Password);
            if (!create.Succeeded)
                return AuthResultDto.Failure(create.Errors.Select(e => e.Description));

            var role = await _userManager.AddToRoleAsync(user, AppRoles.Customer);
            if (!role.Succeeded)
            {
                // Do not leave a role-less account behind.
                await _userManager.DeleteAsync(user);
                return AuthResultDto.Failure(role.Errors.Select(e => e.Description));
            }

            return AuthResultDto.Success(await MapAsync(user));
        }

        public async Task<AuthResultDto> LoginAsync(LoginDto dto, CancellationToken ct = default)
        {
            const string invalid = "Invalid email or password.";

            var user = await _userManager.FindByEmailAsync(dto.Email.Trim());
            if (user is null)
                return AuthResultDto.Failure(invalid);

            if (!user.IsActive)
                return AuthResultDto.Failure("This account is disabled.");

            var result = await _signInManager.PasswordSignInAsync(
                user, dto.Password, dto.RememberMe, lockoutOnFailure: true);

            if (result.IsLockedOut)
                return AuthResultDto.Failure("Account locked after too many failed attempts. Try again later.");

            return result.Succeeded
                ? AuthResultDto.Success(await MapAsync(user))
                : AuthResultDto.Failure(invalid);
        }

        public Task LogoutAsync() => _signInManager.SignOutAsync();

        public async Task<UserDto?> GetUserByIdAsync(int userId, CancellationToken ct = default)
        {
            var user = await _userManager.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId, ct);
            return user is null ? null : await MapAsync(user);
        }

        public async Task<AuthResultDto> AssignRoleAsync(int userId, string role, CancellationToken ct = default)
        {
            if (!AppRoles.All.Contains(role))
                return AuthResultDto.Failure($"Unknown role '{role}'.");

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user is null)
                return AuthResultDto.Failure("User not found.");

            if (await _userManager.IsInRoleAsync(user, role))
                return AuthResultDto.Success(await MapAsync(user));

            var result = await _userManager.AddToRoleAsync(user, role);
            return result.Succeeded
                ? AuthResultDto.Success(await MapAsync(user))
                : AuthResultDto.Failure(result.Errors.Select(e => e.Description));
        }

        private async Task<UserDto> MapAsync(ApplicationUser user) => new()
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Roles = (await _userManager.GetRolesAsync(user)).ToList()
        };
    }
}
