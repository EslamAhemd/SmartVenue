using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueCatalogService : IVenueCatalogService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        private readonly IAuditService _audit;

        public VenueCatalogService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IAuditService audit)
        {
            _context = context;
            _currentUser = currentUser;
            _audit = audit;
        }

        public async Task<VenueOfferingDto> AddVenueOfferingAsync(CreateVenueOfferingDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == dto.VenueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {dto.VenueId} does not exist.");

            var offering = new VenueOffering
            {
                VenueId = dto.VenueId,
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                BasePrice = dto.BasePrice,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueOfferings.AddAsync(offering);
            await _context.SaveChangesAsync();

            return MapToDto(offering);
        }

        public async Task<VenueOfferingDto?> UpdateVenueOfferingAsync(int offeringId, UpdateVenueOfferingDto dto)
        {
            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o => o.Id == offeringId);

            if (offering == null)
                return null;

            var oldPrice = offering.BasePrice;

            offering.Name = dto.Name.Trim();
            offering.Description = dto.Description?.Trim();
            offering.BasePrice = dto.BasePrice;
            offering.IsActive = dto.IsActive;
            offering.UpdatedAt = DateTime.UtcNow;
            offering.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            // AuditLog: price changes (V2 list).
            if (oldPrice != offering.BasePrice)
            {
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.VenuePricesChanged,
                    EntityType = nameof(VenueOffering),
                    EntityId = offering.Id.ToString(),
                    VenueId = offering.VenueId,
                    OldValues = new { BasePrice = oldPrice },
                    NewValues = new { offering.BasePrice }
                });
            }

            return MapToDto(offering);
        }

        public async Task<bool> DeleteVenueOfferingAsync(int offeringId)
        {
            var offering = await _context.VenueOfferings
                .FirstOrDefaultAsync(o => o.Id == offeringId);

            if (offering == null)
                return false;

            _context.VenueOfferings.Remove(offering);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<VenueOfferingDto>> GetVenueOfferingsAsync(int venueId)
        {
            return await _context.VenueOfferings
                .Where(o => o.VenueId == venueId)
                .OrderBy(o => o.Name)
                .Select(o => new VenueOfferingDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    Name = o.Name,
                    Description = o.Description,
                    BasePrice = o.BasePrice,
                    IsActive = o.IsActive
                })
                .ToListAsync();
        }

        public async Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId)
        {
            return await _context.VenuePolicies
                .AsNoTracking()
                .Where(p => p.VenueId == venueId)
                .Select(p => new VenuePolicyDto
                {
                    VenueId = p.VenueId,
                    CancellationCutoffMinutes = p.CancellationCutoffMinutes,
                    MaxPartySize = p.MaxPartySize,
                    RequiresPayment = p.RequiresPayment,
                    HoldMinutes = p.HoldMinutes,
                    WaitingListOfferMinutes = p.WaitingListOfferMinutes,
                    AllowReviews = p.AllowReviews,
                    ShowPublicOccupancy = p.ShowPublicOccupancy,
                    RefundPolicyType = p.RefundPolicyType,
                    FullRefundCutoffMinutes = p.FullRefundCutoffMinutes,
                    PartialRefundPercent = p.PartialRefundPercent
                })
                .FirstOrDefaultAsync();
        }

        public async Task<int?> GetVenueOwnerIdAsync(int venueId)
        {
            return await _context.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId)
                .Select(v => v.OwnerId)
                .FirstOrDefaultAsync();
        }

        public async Task<List<int>> GetOwnedVenueIdsAsync(int ownerId)
        {
            return await _context.Venues
                .AsNoTracking()
                .Where(v => v.OwnerId == ownerId)
                .Select(v => v.Id)
                .ToListAsync();
        }

        private static VenueOfferingDto MapToDto(VenueOffering offering)
        {
            return new VenueOfferingDto
            {
                Id = offering.Id,
                VenueId = offering.VenueId,
                Name = offering.Name,
                Description = offering.Description,
                BasePrice = offering.BasePrice,
                IsActive = offering.IsActive
            };
        }
    }
}
