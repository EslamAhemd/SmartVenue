using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.DTOs.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Administration
{
    public interface IUserManagementService
    {
        Task<OperationResultDto<UserDto>> UpdateUserProfileAsync(int userId, UpdateUserProfileDto dto, CancellationToken ct = default);

        Task<PagedResultDto<UserDto>> GetAllUsersAsync(UserListFilterDto filter, CancellationToken ct = default);

        /// <summary>Enable / disable an account. Audited. Disabling signs the user out (security stamp) and cannot target yourself or the last active admin.</summary>
        Task<OperationResultDto<UserDto>> UpdateUserStatusAsync(int userId, UpdateUserStatusDto dto, CancellationToken ct = default);
    }
}
