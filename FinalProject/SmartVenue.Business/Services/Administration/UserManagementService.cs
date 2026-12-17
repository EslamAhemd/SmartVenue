using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.DTOs.Identity;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Administration
{
    
    public sealed class UserManagementService : IUserManagementService
    {
        private const int MaxPageSize = 100;

        private readonly UserManager<ApplicationUser> _users;
        private readonly IAppDbContext _db;
        private readonly IAuditService _audit;
        private readonly ICurrentUserService _currentUser;

        public UserManagementService(
            UserManager<ApplicationUser> users,
            IAppDbContext db,
            IAuditService audit,
            ICurrentUserService currentUser)
        {
            _users = users;
            _db = db;
            _audit = audit;
            _currentUser = currentUser;
        }

        public async Task<PagedResultDto<UserDto>> GetAllUsersAsync(UserListFilterDto filter, CancellationToken ct = default)
        {
            var page = Math.Max(1, filter.Page);
            var pageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);

            var query = _users.Users.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var s = filter.Search.Trim();
                query = query.Where(u =>
                    u.FullName.Contains(s) ||
                    (u.Email != null && u.Email.Contains(s)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(s)));
            }

            if (filter.IsActive.HasValue)
                query = query.Where(u => u.IsActive == filter.IsActive.Value);

            if (!string.IsNullOrWhiteSpace(filter.Role))
            {
                if (!AppRoles.All.Contains(filter.Role))
                    return new PagedResultDto<UserDto> { Page = page, PageSize = pageSize };

                var ids = (await _users.GetUsersInRoleAsync(filter.Role)).Select(u => u.Id).ToList();
                query = query.Where(u => ids.Contains(u.Id));
            }

            var total = await query.CountAsync(ct);

            var rows = await query
                .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            var items = new List<UserDto>(rows.Count);
            foreach (var u in rows)
                items.Add(await MapAsync(u));

            return new PagedResultDto<UserDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
        }

        public async Task<OperationResultDto<UserDto>> UpdateUserProfileAsync(
            int userId, UpdateUserProfileDto dto, CancellationToken ct = default)
        {
            var fullName = dto.FullName?.Trim() ?? string.Empty;
            if (fullName.Length == 0)
                return OperationResultDto<UserDto>.Failure("Full name is required.");
            if (fullName.Length > 150)
                return OperationResultDto<UserDto>.Failure("Full name is too long (max 150 characters).");

            var user = await _users.FindByIdAsync(userId.ToString());
            if (user is null)
                return OperationResultDto<UserDto>.Missing("User not found.");

            var phone = string.IsNullOrWhiteSpace(dto.PhoneNumber) ? null : dto.PhoneNumber.Trim();
            var old = new { user.FullName, user.PhoneNumber };

            if (old.FullName == fullName && old.PhoneNumber == phone)
                return OperationResultDto<UserDto>.Success(await MapAsync(user));

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            user.FullName = fullName;
            user.PhoneNumber = phone;

            var update = await _users.UpdateAsync(user);
            if (!update.Succeeded)
                return OperationResultDto<UserDto>.Failure(update.Errors.Select(e => e.Description).ToArray());

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.UserProfileUpdated,
                EntityType = nameof(ApplicationUser),
                EntityId = user.Id.ToString(),
                OldValues = old,
                NewValues = new { user.FullName, user.PhoneNumber }
            }, ct);

            await tx.CommitAsync(ct);
            return OperationResultDto<UserDto>.Success(await MapAsync(user));
        }

        public async Task<OperationResultDto<UserDto>> UpdateUserStatusAsync(
            int userId, UpdateUserStatusDto dto, CancellationToken ct = default)
        {
            var user = await _users.FindByIdAsync(userId.ToString());
            if (user is null)
                return OperationResultDto<UserDto>.Missing("User not found.");

            if (user.IsActive == dto.IsActive)
                return OperationResultDto<UserDto>.Success(await MapAsync(user));

            if (!dto.IsActive)
            {
                if (string.IsNullOrWhiteSpace(dto.Reason))
                    return OperationResultDto<UserDto>.Failure("A reason is required to disable an account.");

                if (_currentUser.UserId == userId)
                    return OperationResultDto<UserDto>.Failure("You cannot disable your own account.");

                if (await _users.IsInRoleAsync(user, AppRoles.PlatformAdmin))
                {
                    var activeAdmins = (await _users.GetUsersInRoleAsync(AppRoles.PlatformAdmin)).Count(a => a.IsActive);
                    if (activeAdmins <= 1)
                        return OperationResultDto<UserDto>.Failure("You cannot disable the last active platform admin.");
                }
            }

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var oldStatus = user.IsActive;
            user.IsActive = dto.IsActive;

            var update = await _users.UpdateAsync(user);
            if (!update.Succeeded)
                return OperationResultDto<UserDto>.Failure(update.Errors.Select(e => e.Description).ToArray());

            // Disabled users are signed out on their next request (cookie validation compares the security stamp).
            if (!dto.IsActive)
                await _users.UpdateSecurityStampAsync(user);

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.UserStatusChanged,
                EntityType = nameof(ApplicationUser),
                EntityId = user.Id.ToString(),
                OldValues = new { IsActive = oldStatus },
                NewValues = new { IsActive = dto.IsActive, Reason = dto.Reason?.Trim() }
            }, ct);

            await tx.CommitAsync(ct);
            return OperationResultDto<UserDto>.Success(await MapAsync(user));
        }

        private async Task<UserDto> MapAsync(ApplicationUser user) => new()
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Roles = (await _users.GetRolesAsync(user)).ToList()
        };
    }
}
