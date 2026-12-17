using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.VenueEmployee;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Visits
{
    public class VenueEmployeeService : IVenueEmployeeService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueCatalogService _venueCatalog;

        public VenueEmployeeService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IVenueCatalogService venueCatalog)
        {
            _context = context;
            _currentUser = currentUser;
            _venueCatalog = venueCatalog;
        }

        public async Task<VenueEmployeeDto> AddVenueEmployeeAsync(
            CreateVenueEmployeeDto dto)
        {
            await EnsureVenueOwnerAsync(dto.VenueId);

            var userExists = await _context.ApplicationUsers
                .AnyAsync(u => u.Id == dto.UserId);

            if (!userExists)
                throw new Exception("User not found.");

            var alreadyExists = await _context.VenueEmployees
                .AnyAsync(e =>
                    e.UserId == dto.UserId &&
                    e.VenueId == dto.VenueId);

            if (alreadyExists)
                throw new Exception(
                    "This user is already assigned to this venue.");

            var employee = new VenueEmployee
            {
                UserId = dto.UserId,
                VenueId = dto.VenueId,
                IsActive = true,
                CanScanTickets = dto.CanScanTickets,
                CanRegisterWalkIn = dto.CanRegisterWalkIn,
                CanAdjustOccupancy = dto.CanAdjustOccupancy,
                CanConfirmCashPayments = dto.CanConfirmCashPayments,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueEmployees.AddAsync(employee);
            await _context.SaveChangesAsync();

            return await GetEmployeeDtoAsync(employee.Id);
        }

        public async Task<List<VenueEmployeeDto>> GetVenueEmployeesAsync(
            int venueId)
        {
            await EnsureVenueOwnerAsync(venueId);

            var employees = await _context.VenueEmployees
                .AsNoTracking()
                .Include(e => e.User)
                .Where(e => e.VenueId == venueId)
                .ToListAsync();

            return employees.Select(MapToDto).ToList();
        }

        public async Task<VenueEmployeeDto?> GetEmployeeByIdAsync(
            int employeeId)
        {
            var employee = await _context.VenueEmployees
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (employee == null)
                return null;

            await EnsureVenueOwnerAsync(employee.VenueId);

            return MapToDto(employee);
        }

        public async Task<VenueEmployeeDto?> UpdateVenueEmployeeAsync(
            int employeeId,
            UpdateVenueEmployeeDto dto)
        {
            var employee = await _context.VenueEmployees
                .Include(e => e.User)
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (employee == null)
                return null;

            await EnsureVenueOwnerAsync(employee.VenueId);

            employee.IsActive = dto.IsActive;
            employee.CanScanTickets = dto.CanScanTickets;
            employee.CanRegisterWalkIn = dto.CanRegisterWalkIn;
            employee.CanAdjustOccupancy = dto.CanAdjustOccupancy;
            employee.CanConfirmCashPayments = dto.CanConfirmCashPayments;
            employee.UpdatedAt = DateTime.UtcNow;
            employee.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            return MapToDto(employee);
        }

        public async Task<bool> DeactivateVenueEmployeeAsync(int employeeId)
        {
            var employee = await _context.VenueEmployees
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (employee == null)
                return false;

            await EnsureVenueOwnerAsync(employee.VenueId);

            if (!employee.IsActive)
                return false;

            employee.IsActive = false;
            employee.UpdatedAt = DateTime.UtcNow;
            employee.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<bool> HasPermissionAsync(
            int userId,
            int venueId,
            string permission)
        {
            var normalized = permission?.Trim().ToLowerInvariant();

            if (normalized is not ("canscantickets" or "canregisterwalkin" or
                                   "canadjustoccupancy" or "canconfirmcashpayments"))
                return false;

            // The owner implicitly holds every permission of his venue.
            var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(venueId);
            if (ownerId == userId)
                return true;

            var employee = await _context.VenueEmployees
                .AsNoTracking()
                .FirstOrDefaultAsync(e =>
                    e.UserId == userId &&
                    e.VenueId == venueId &&
                    e.IsActive);

            if (employee == null)
                return false;

            return normalized switch
            {
                "canscantickets" => employee.CanScanTickets,
                "canregisterwalkin" => employee.CanRegisterWalkIn,
                "canadjustoccupancy" => employee.CanAdjustOccupancy,
                "canconfirmcashpayments" => employee.CanConfirmCashPayments,
                _ => false
            };
        }

        public async Task<List<int>> GetManagedVenueIdsAsync(int userId, string permission)
        {
            var ids = await _venueCatalog.GetOwnedVenueIdsAsync(userId);

            var normalized = permission?.Trim().ToLowerInvariant();

            var employeeVenueIds = await _context.VenueEmployees
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.IsActive &&
                    ((normalized == "canscantickets" && e.CanScanTickets) ||
                     (normalized == "canregisterwalkin" && e.CanRegisterWalkIn) ||
                     (normalized == "canadjustoccupancy" && e.CanAdjustOccupancy) ||
                     (normalized == "canconfirmcashpayments" && e.CanConfirmCashPayments)))
                .Select(e => e.VenueId)
                .ToListAsync();

            return ids.Union(employeeVenueIds).Distinct().ToList();
        }

        public async Task<List<int>> GetEmployeeVenueIdsAsync(int userId)
        {
            return await _context.VenueEmployees
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.IsActive)
                .Select(e => e.VenueId)
                .ToListAsync();
        }

        public async Task<List<int>> GetActiveEmployeeUserIdsAsync(int venueId)
        {
            return await _context.VenueEmployees
                .AsNoTracking()
                .Where(e => e.VenueId == venueId && e.IsActive)
                .Select(e => e.UserId)
                .ToListAsync();
        }

        // Verify that the current user owns the venue
        private async Task EnsureVenueOwnerAsync(int venueId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var ownerId = await _venueCatalog.GetVenueOwnerIdAsync(venueId);

            if (ownerId == null)
                throw new Exception("Venue not found.");

            if (ownerId.Value != userId.Value)
                throw new UnauthorizedAccessException(
                    "You are not allowed to manage employees for this venue.");
        }

        private async Task<VenueEmployeeDto> GetEmployeeDtoAsync(int employeeId)
        {
            var employee = await _context.VenueEmployees
                .AsNoTracking()
                .Include(e => e.User)
                .FirstAsync(e => e.Id == employeeId);

            return MapToDto(employee);
        }

        private static VenueEmployeeDto MapToDto(VenueEmployee employee)
        {
            return new VenueEmployeeDto
            {
                Id = employee.Id,
                UserId = employee.UserId,
                EmployeeName = employee.User.UserName ?? string.Empty,
                Email = employee.User.Email ?? string.Empty,
                VenueId = employee.VenueId,
                IsActive = employee.IsActive,
                CanScanTickets = employee.CanScanTickets,
                CanRegisterWalkIn = employee.CanRegisterWalkIn,
                CanAdjustOccupancy = employee.CanAdjustOccupancy,
                CanConfirmCashPayments = employee.CanConfirmCashPayments
            };
        }
    }
}
