using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueDiscoveryService : IVenueDiscoveryService
    {

        private readonly IAppDbContext _context;
        private readonly IOccupancyService _occupancy;
        private readonly IPlatformSettingsReader _settings;
        private readonly ICurrentUserService? _currentUser;
        private readonly IVenueEmployeeService? _employees;

        public VenueDiscoveryService(
            IAppDbContext context,
            IOccupancyService occupancy,
            IPlatformSettingsReader settings,
            ICurrentUserService? currentUser = null,
            IVenueEmployeeService? employees = null)
        {
            _context = context;
            _occupancy = occupancy;
            _settings = settings;
            _currentUser = currentUser;
            _employees = employees;
        }

        public async Task<List<VenueListItemDto>> GetAllVenuesAsync()
        {
            var venues = await BasePublicDiscoveryQuery()
                .OrderByDescending(v => v.IsContracted)
                .ThenByDescending(v => v.Id)
                .ToListAsync();

            var ids = venues.Select(v => v.Id).ToList();
            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();
            var occupancyLookup = await _occupancy.GetOccupancyForVenuesAsync(ids);
            var statusLookup = await _occupancy.GetOccupancyStatusesAsync(ids);
            var staffVenueIds = await GetPrivilegedVenueIdsAsync();

            return venues
                .Select(v => MapListItem(
                    v,
                    occupancyLookup.GetValueOrDefault(v.Id, 0),
                    statusLookup.GetValueOrDefault(v.Id, "Available"),
                    crowdedPct,
                    fullPct,
                    staffVenueIds))
                .ToList();
        }

        public Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchDto searchDto)
        {
            return SearchVenuesAsync(new VenueSearchFilterDto
            {
                SearchTerm = searchDto.SearchTerm,
                City = searchDto.City,
                VenueType = searchDto.VenueType,
                MaxPrice = searchDto.MaxPrice,
                PageNumber = searchDto.PageNumber,
                PageSize = searchDto.PageSize
            });
        }

        public async Task<List<VenueListItemDto>> SearchVenuesAsync(VenueSearchFilterDto filterDto)
        {
            var query = BasePublicDiscoveryQuery();

            if (!string.IsNullOrWhiteSpace(filterDto.SearchTerm))
            {
                var term = filterDto.SearchTerm.Trim().ToLower();
                query = query.Where(v =>
                    v.Name.ToLower().Contains(term) ||
                    (v.Description != null && v.Description.ToLower().Contains(term)) ||
                    v.Address.ToLower().Contains(term) ||
                    v.City.ToLower().Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(filterDto.City))
            {
                var city = filterDto.City.Trim().ToLower();
                query = query.Where(v => v.City.ToLower().Contains(city));
            }

            if (filterDto.VenueType.HasValue)
            {
                query = query.Where(v => v.VenueType == filterDto.VenueType.Value);
            }

            if (filterDto.MinRating.HasValue)
            {
                var minRating = filterDto.MinRating.Value;
                query = query.Where(v => v.AverageRating >= minRating);
            }

            if (filterDto.IsContracted.HasValue)
            {
                query = query.Where(v => v.IsContracted == filterDto.IsContracted.Value);
            }

            if (filterDto.PartnershipStatus.HasValue)
            {
                var status = filterDto.PartnershipStatus.Value;
                query = query.Where(v => v.Partnership != null && v.Partnership.Status == status);
            }

            if (filterDto.MaxPrice.HasValue)
            {
                var max = filterDto.MaxPrice.Value;
                query = query.Where(v => v.Offerings.Any(o => o.IsActive && o.BasePrice <= max));
            }

            var pageNumber = filterDto.PageNumber > 0 ? filterDto.PageNumber : 1;
            var pageSize = filterDto.PageSize > 0 ? filterDto.PageSize : 12;

            var orderedQuery = query
                .OrderByDescending(v => v.IsContracted)
                .ThenByDescending(v => v.Id);

            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();
            var staffVenueIds = await GetPrivilegedVenueIdsAsync();

            if (!string.IsNullOrWhiteSpace(filterDto.CrowdLevel))
            {
                var candidates = await orderedQuery.ToListAsync();
                var candidateIds = candidates.Select(v => v.Id).ToList();
                var candidateOccupancy = await _occupancy.GetOccupancyForVenuesAsync(candidateIds);
                var candidateStatuses = await _occupancy.GetOccupancyStatusesAsync(candidateIds);
                var desiredStatus = NormalizeCrowdStatus(filterDto.CrowdLevel);

                return candidates
                    .Select(v => MapListItem(
                        v,
                        candidateOccupancy.GetValueOrDefault(v.Id, 0),
                        candidateStatuses.GetValueOrDefault(v.Id, "Available"),
                        crowdedPct,
                        fullPct,
                        staffVenueIds))
                    .Where(item => string.Equals(item.OccupancyStatus, desiredStatus, StringComparison.OrdinalIgnoreCase))
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();
            }

            var venues = await orderedQuery
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var venueIds = venues.Select(v => v.Id).ToList();
            var occupancyLookup = await _occupancy.GetOccupancyForVenuesAsync(venueIds);
            var statusLookup = await _occupancy.GetOccupancyStatusesAsync(venueIds);
            return venues
                .Select(v => MapListItem(
                    v,
                    occupancyLookup.GetValueOrDefault(v.Id, 0),
                    statusLookup.GetValueOrDefault(v.Id, "Available"),
                    crowdedPct,
                    fullPct,
                    staffVenueIds))
                .ToList();
        }

        public async Task<VenueDetailsDto?> GetVenueDetailsAsync(int venueId)
        {
            var venue = await _context.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId && v.Status == VenueStatus.Published)
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.OperatingHours)
                .Include(v => v.ExternalBookingLinks.Where(l => l.IsActive))
                .Include(v => v.Offerings.Where(o => o.IsActive))
                .Include(v => v.Sessions.Where(s => s.IsActive))
                    .ThenInclude(s => s.VenueOffering)
                .Include(v => v.Sessions.Where(s => s.IsActive))
                    .ThenInclude(s => s.TicketTypes.Where(t => t.IsActive))
                .FirstOrDefaultAsync();

            if (venue == null)
                return null;

            var (crowdedPct, fullPct) = await GetThresholdSettingsAsync();
            var staffVenueIds = await GetPrivilegedVenueIdsAsync();
            var publicOccupancyAllowed = venue.Policy?.ShowPublicOccupancy ?? venue.IsContracted;
            var canViewExact = CanViewExactOccupancy(venue, publicOccupancyAllowed, staffVenueIds);
            var insideNow = canViewExact ? await _occupancy.GetCurrentOccupancyAsync(venueId) : 0;
            var occupancyStatus = await _occupancy.GetOccupancyStatusAsync(venueId);

            var primaryImg = venue.Images.FirstOrDefault(i => i.IsPrimary)?.Url
                ?? venue.Images.FirstOrDefault()?.Url
                ?? GetDefaultImageByType(venue.VenueType, venue.Id);

            return new VenueDetailsDto
            {
                Id = venue.Id,
                OwnerId = venue.OwnerId,
                Name = venue.Name,
                Description = venue.Description,
                VenueType = venue.VenueType,
                Address = venue.Address,
                City = venue.City,
                ContactPhone = venue.ContactPhone,
                WebsiteUrl = venue.WebsiteUrl,
                TotalCapacity = venue.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted,
                PartnershipStatus = venue.Partnership?.Status,
                PrimaryImageUrl = primaryImg,
                Rating = venue.ReviewCount > 0 ? (double)venue.AverageRating : 4.8,
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                InsideNow = insideNow,
                CurrentOccupancy = insideNow,
                ShowPublicOccupancy = publicOccupancyAllowed,
                CanViewExactOccupancy = canViewExact,
                OccupancyStatus = occupancyStatus,
                CrowdedThresholdPct = crowdedPct,
                FullThresholdPct = fullPct,
                Policy = venue.Policy == null ? null : new VenuePolicyDto
                {
                    VenueId = venue.Policy.VenueId,
                    CancellationCutoffMinutes = venue.Policy.CancellationCutoffMinutes,
                    MaxPartySize = venue.Policy.MaxPartySize,
                    RequiresPayment = venue.Policy.RequiresPayment,
                    HoldMinutes = venue.Policy.HoldMinutes,
                    WaitingListOfferMinutes = venue.Policy.WaitingListOfferMinutes,
                    AllowReviews = venue.Policy.AllowReviews,
                    ShowPublicOccupancy = venue.Policy.ShowPublicOccupancy,
                    RefundPolicyType = venue.Policy.RefundPolicyType,
                    FullRefundCutoffMinutes = venue.Policy.FullRefundCutoffMinutes,
                    PartialRefundPercent = venue.Policy.PartialRefundPercent
                },
                Partnership = venue.Partnership == null ? null : new VenuePartnershipDto
                {
                    Id = venue.Partnership.Id,
                    VenueId = venue.Partnership.VenueId,
                    Status = venue.Partnership.Status,
                    CommissionPercent = venue.Partnership.CommissionPercent,
                    ServiceFee = venue.Partnership.ServiceFee,
                    AgreementStartDate = venue.Partnership.AgreementStartDate,
                    AgreementEndDate = venue.Partnership.AgreementEndDate,
                    Notes = venue.Partnership.Notes,
                    ManagedByUserId = venue.Partnership.ManagedByUserId
                },
                Images = venue.Images.OrderBy(i => i.SortOrder).Select(i => new VenueImageDto
                {
                    Id = i.Id,
                    VenueId = i.VenueId,
                    Url = i.Url,
                    IsPrimary = i.IsPrimary,
                    SortOrder = i.SortOrder
                }).ToList(),
                OperatingHours = venue.OperatingHours
                    .OrderBy(h => h.DayOfWeek)
                    .Select(h => new VenueOperatingHourDto
                    {
                        Id = h.Id,
                        VenueId = h.VenueId,
                        DayOfWeek = h.DayOfWeek,
                        OpenTime = h.OpenTime,
                        CloseTime = h.CloseTime,
                        IsClosed = h.IsClosed
                    }).ToList(),
                ExternalBookingLinks = venue.ExternalBookingLinks
                    .OrderByDescending(l => l.IsVerified)
                    .ThenBy(l => l.Id)
                    .Select(l => new ExternalBookingLinkDto
                    {
                        Id = l.Id,
                        VenueId = l.VenueId,
                        Url = l.Url,
                        Label = l.Label,
                        IsVerified = l.IsVerified,
                        VerifiedByUserId = l.VerifiedByUserId,
                        VerifiedAt = l.VerifiedAt,
                        IsActive = l.IsActive
                    }).ToList(),
                Offerings = venue.Offerings.Select(o => new VenueOfferingDto
                {
                    Id = o.Id,
                    VenueId = o.VenueId,
                    Name = o.Name,
                    Description = o.Description,
                    BasePrice = o.BasePrice,
                    IsActive = o.IsActive
                }).ToList(),
                Sessions = venue.Sessions.Select(s => new VenueSessionDto
                {
                    Id = s.Id,
                    VenueId = s.VenueId,
                    VenueOfferingId = s.VenueOfferingId,
                    OfferingName = s.VenueOffering?.Name ?? string.Empty,
                    Name = s.Name,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    DaysOfWeek = s.DaysOfWeek,
                    DefaultCapacity = s.DefaultCapacity,
                    IsActive = s.IsActive,
                    TicketTypes = s.TicketTypes.Select(t => new SessionTicketTypeDto
                    {
                        Id = t.Id,
                        VenueSessionId = t.VenueSessionId,
                        Name = t.Name,
                        Price = t.Price,
                        IsActive = t.IsActive
                    }).ToList()
                }).ToList()
            };
        }

        private IQueryable<Venue> BasePublicDiscoveryQuery()
        {
            return _context.Venues
                .AsNoTracking()
                .Where(v => v.Status == VenueStatus.Published)
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .Include(v => v.ExternalBookingLinks);
        }

        private async Task<(int CrowdedPct, int FullPct)> GetThresholdSettingsAsync()
        {
            var crowdedPct = await _settings.GetIntAsync(PlatformSettingKeys.CrowdedThresholdPercent, 70);
            var fullPct = await _settings.GetIntAsync(PlatformSettingKeys.FullThresholdPercent, 90);
            return (crowdedPct, fullPct);
        }

        private static string NormalizeCrowdStatus(string raw)
        {
            var trimmed = raw.Trim();
            if (trimmed.Equals("Low", StringComparison.OrdinalIgnoreCase)) return "Available";
            if (trimmed.Equals("Moderate", StringComparison.OrdinalIgnoreCase)) return "Crowded";
            if (trimmed.Equals("Busy", StringComparison.OrdinalIgnoreCase)) return "Full";
            return trimmed;
        }

        private async Task<HashSet<int>> GetPrivilegedVenueIdsAsync()
        {
            var set = new HashSet<int>();
            if (_currentUser?.UserId is not int userId || _employees == null)
                return set;

            var employeeVenueIds = await _employees.GetEmployeeVenueIdsAsync(userId);
            foreach (var id in employeeVenueIds)
                set.Add(id);

            return set;
        }

        private bool CanViewExactOccupancy(Venue venue, bool publicOccupancyAllowed, HashSet<int> staffVenueIds)
        {
            if (publicOccupancyAllowed)
                return true;

            if (_currentUser?.IsInRole("PlatformAdmin") == true)
                return true;

            if (_currentUser?.UserId is int userId &&
                ((venue.OwnerId.HasValue && venue.OwnerId.Value == userId) || staffVenueIds.Contains(venue.Id)))
                return true;

            return false;
        }
        private static string GetDefaultImageByType(VenueType venueType, int venueId)
        {
            var isEven = venueId % 2 == 0;
            return venueType switch
            {
                VenueType.SwimmingPool => isEven ? "/images/venues/swimming-pool.jpg" : "/images/venues/swimming-pool2.jpg",
                VenueType.Gym => isEven ? "/images/venues/gym.jpg" : "/images/venues/gym2.jpg",
                VenueType.Cinema => isEven ? "/images/venues/cinema.jpg" : "/images/venues/cinema2.jpg",
                VenueType.GamingCenter => "/images/venues/cafe.jpg",
                VenueType.SportsClub => isEven ? "/images/venues/gym2.jpg" : "/images/venues/swimming-pool2.jpg",
                _ => "/images/venues/cafe.jpg"
            };
        }

        private VenueListItemDto MapListItem(
            Venue v,
            int insideNow,
            string occupancyStatus,
            int crowdedPct,
            int fullPct,
            HashSet<int> staffVenueIds)
        {
            var verifiedLink = v.ExternalBookingLinks
                .Where(l => l.IsActive && l.IsVerified)
                .OrderBy(l => l.Id)
                .FirstOrDefault();

            var publicOccupancyAllowed = v.Policy?.ShowPublicOccupancy ?? v.IsContracted;
            var canViewExact = CanViewExactOccupancy(v, publicOccupancyAllowed, staffVenueIds);
            var visibleInsideNow = canViewExact ? insideNow : 0;

            return new VenueListItemDto
            {
                Id = v.Id,
                Name = v.Name,
                Description = v.Description,
                VenueType = v.VenueType,
                Address = v.Address,
                City = v.City,
                TotalCapacity = v.TotalCapacity,
                PrimaryImageUrl = v.Images.FirstOrDefault(i => i.IsPrimary)?.Url
                    ?? v.Images.FirstOrDefault()?.Url
                    ?? GetDefaultImageByType(v.VenueType, v.Id),
                MinPrice = v.Offerings.Where(o => o.IsActive).Select(o => o.BasePrice).DefaultIfEmpty(0m).Min(),
                InsideNow = visibleInsideNow,
                CurrentOccupancy = visibleInsideNow,
                Rating = v.ReviewCount > 0 ? (double)v.AverageRating : 4.8,
                AverageRating = v.AverageRating,
                ReviewCount = v.ReviewCount,
                IsContracted = v.IsContracted,
                PartnershipStatus = v.Partnership?.Status,
                ShowPublicOccupancy = publicOccupancyAllowed,
                CanViewExactOccupancy = canViewExact,
                OccupancyStatus = occupancyStatus,
                CrowdModerateThresholdPct = crowdedPct,
                CrowdBusyThresholdPct = fullPct,
                PrimaryExternalBookingUrl = verifiedLink?.Url,
                PrimaryExternalBookingLabel = verifiedLink?.Label
            };

        }
    }
}
