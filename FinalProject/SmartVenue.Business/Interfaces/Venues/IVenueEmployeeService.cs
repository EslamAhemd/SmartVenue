
using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.VenueEmployee;

namespace SmartVenue.Business.Interfaces.Venues
{
    /// <summary>Member 3 (Access). V1: Entity only. V2: full service.</summary>
    public interface IVenueEmployeeService
    {
        Task<VenueEmployeeDto> AddVenueEmployeeAsync(CreateVenueEmployeeDto dto);

        // Get all employees for a specific venue
        Task<List<VenueEmployeeDto>> GetVenueEmployeesAsync(int venueId);

        // Get employee details
        Task<VenueEmployeeDto?> GetEmployeeByIdAsync(int employeeId);

        Task<VenueEmployeeDto?> UpdateVenueEmployeeAsync(
            int employeeId,
            UpdateVenueEmployeeDto dto);

        Task<bool> DeactivateVenueEmployeeAsync(int employeeId);

        /// <summary>
        /// true when the user is the venue OWNER (implicit: all permissions) or an active employee holding
        /// the permission: CanScanTickets | CanRegisterWalkIn | CanAdjustOccupancy | CanConfirmCashPayments.
        /// Every module uses this instead of reading VenueEmployees / Venues itself.
        /// </summary>
        Task<bool> HasPermissionAsync(int userId, int venueId, string permission);

        /// <summary>Venues the user owns plus venues where he is an active employee with the permission.</summary>
        Task<List<int>> GetManagedVenueIdsAsync(int userId, string permission);

        /// <summary>Venues where the user is an active employee (any permission). Support inbox uses it.</summary>
        Task<List<int>> GetEmployeeVenueIdsAsync(int userId);

        /// <summary>Active employee user ids of a venue (used by Support routing). System use, no owner check.</summary>
        Task<List<int>> GetActiveEmployeeUserIdsAsync(int venueId);
    }
}
