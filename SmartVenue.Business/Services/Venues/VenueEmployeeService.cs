using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.DTOs.VenueEmployee;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueEmployeeService : IVenueEmployeeService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        public VenueEmployeeService(
            IAppDbContext context,
            ICurrentUserService currentUser)
        {
            _context = context;
            _currentUser = currentUser;
        }

        // Add a new employee to a venue
        public async Task<VenueEmployeeDto> AddEmployeeAsync(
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
                CanAdjustOccupancy = dto.CanAdjustOccupancy
            };

            await _context.VenueEmployees.AddAsync(employee);
            await _context.SaveChangesAsync();

            return await GetEmployeeDtoAsync(employee.Id);
        }

        // Get all employees for a specific venue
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

        // Get employee details
        public async Task<VenueEmployeeDto?> GetEmployeeByIdAsync(
            int employeeId)
        {
            var employee = await _context.VenueEmployees
                .Include(e => e.User)
                .Include(e => e.Venue)
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (employee == null)
                return null;

            await EnsureVenueOwnerAsync(employee.VenueId);

            return MapToDto(employee);
        }

        // Update employee permissions and status
        public async Task<VenueEmployeeDto?> UpdateEmployeeAsync(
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

            await _context.SaveChangesAsync();

            return MapToDto(employee);
        }

        // Deactivate an employee
        public async Task<bool> DeactivateEmployeeAsync(int employeeId)
        {
            var employee = await _context.VenueEmployees
                .Include(e => e.Venue)
                .FirstOrDefaultAsync(e => e.Id == employeeId);

            if (employee == null)
                return false;

            await EnsureVenueOwnerAsync(employee.VenueId);

            if (!employee.IsActive)
                return false;

            employee.IsActive = false;

            await _context.SaveChangesAsync();

            return true;
        }

        // Check whether an employee has a specific permission
        public async Task<bool> HasPermissionAsync(
            int userId,
            int venueId,
            string permission)
        {
            var employee = await _context.VenueEmployees
                .AsNoTracking()
                .FirstOrDefaultAsync(e =>
                    e.UserId == userId &&
                    e.VenueId == venueId &&
                    e.IsActive);

            if (employee == null)
                return false;

            return permission?.Trim().ToLowerInvariant() switch
            {
                "canscantickets" => employee.CanScanTickets,
                "canregisterwalkin" => employee.CanRegisterWalkIn,
                "canadjustoccupancy" => employee.CanAdjustOccupancy,
                _ => false
            };
        }

        // Verify that the current user owns the venue
        private async Task EnsureVenueOwnerAsync(int venueId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var venue = await _context.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                throw new Exception("Venue not found.");

            if (venue.OwnerId != userId.Value)
                throw new UnauthorizedAccessException(
                    "You are not allowed to manage employees for this venue.");
        }

        // Get employee DTO
        private async Task<VenueEmployeeDto> GetEmployeeDtoAsync(int employeeId)
        {
            var employee = await _context.VenueEmployees
                .AsNoTracking()
                .Include(e => e.User)
                .FirstAsync(e => e.Id == employeeId);

            return MapToDto(employee);
        }

        // Map entity to DTO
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
                CanAdjustOccupancy = employee.CanAdjustOccupancy
            };
        }
    }
}
