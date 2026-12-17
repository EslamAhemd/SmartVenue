using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Venues
{
    public class VenueManagementService : IVenueManagementService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;

        private readonly IAuditService _audit;
        private readonly IOccupancyService _occupancy;

        // Dashboard numbers come from the owners' interfaces (Booking / Payments / Access).
        // Lazy: those services call back into Venues, so a constructor cycle must be avoided.
        private readonly Lazy<IBookingService> _bookings;
        private readonly Lazy<IPaymentService> _payments;
        private readonly Lazy<IVisitService> _visits;

        public VenueManagementService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IAuditService audit,
            IOccupancyService occupancy,
            Lazy<IBookingService> bookings,
            Lazy<IPaymentService> payments,
            Lazy<IVisitService> visits)
        {
            _context = context;
            _currentUser = currentUser;
            _audit = audit;
            _occupancy = occupancy;
            _bookings = bookings;
            _payments = payments;
            _visits = visits;
        }

        public async Task<VenueDto> CreateVenueAsync(CreateVenueDto dto)
        {
            var ownerId = dto.OwnerId > 0
                ? dto.OwnerId
                : (_currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated to create a venue."));

            var venue = new Venue
            {
                OwnerId = ownerId,
                Name = dto.Name.Trim(),
                Description = dto.Description?.Trim(),
                VenueType = dto.VenueType,
                Address = dto.Address.Trim(),
                City = dto.City.Trim(),
                TotalCapacity = dto.TotalCapacity,
                Status = VenueStatus.Draft,
                IsContracted = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.Venues.AddAsync(venue);
            await _context.SaveChangesAsync();

            // Create default policy for new venue
            var policy = new VenuePolicy
            {
                VenueId = venue.Id,
                CancellationCutoffMinutes = 60,
                MaxPartySize = 10,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };
            await _context.VenuePolicies.AddAsync(policy);
            await _context.SaveChangesAsync();

            return MapToDto(venue);
        }

        public async Task<VenueDto?> UpdateVenueAsync(int venueId, UpdateVenueDto dto)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return null;

            var oldValues = new
            {
                venue.Name,
                venue.Address,
                venue.City,
                venue.TotalCapacity,
                venue.Status,
                venue.IsContracted
            };

            venue.Name = dto.Name.Trim();
            venue.Description = dto.Description?.Trim();
            venue.VenueType = dto.VenueType;
            venue.Address = dto.Address.Trim();
            venue.City = dto.City.Trim();
            venue.TotalCapacity = dto.TotalCapacity;
            venue.Status = dto.Status;
            venue.IsContracted = dto.IsContracted;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            // AuditLog: venue data and capacity changes (V2 list).
            var newValues = new
            {
                venue.Name,
                venue.Address,
                venue.City,
                venue.TotalCapacity,
                venue.Status,
                venue.IsContracted
            };

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = oldValues.TotalCapacity != venue.TotalCapacity
                    ? AuditActions.VenueCapacityChanged
                    : AuditActions.VenueUpdated,
                EntityType = nameof(Venue),
                EntityId = venue.Id.ToString(),
                VenueId = venue.Id,
                OldValues = oldValues,
                NewValues = newValues
            });

            return MapToDto(venue);
        }

        public async Task<bool> DeleteVenueAsync(int venueId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            _context.Venues.Remove(venue);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueDetailsDto?> GetVenueByIdAsync(int venueId)
        {
            var venue = await _context.Venues
                .Include(v => v.Policy)
                .Include(v => v.Partnership)
                .Include(v => v.Images)
                .Include(v => v.Offerings)
                .Include(v => v.OperatingHours)
                .Include(v => v.ExternalBookingLinks.Where(l => l.IsActive))
                .Include(v => v.Sessions)
                    .ThenInclude(s => s.VenueOffering)
                .Include(v => v.Sessions)
                    .ThenInclude(s => s.TicketTypes)
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return null;

            var insideNow = await _occupancy.GetCurrentOccupancyAsync(venueId);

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
                TotalCapacity = venue.TotalCapacity,
                Status = venue.Status,
                IsContracted = venue.IsContracted,
                PartnershipStatus = venue.Partnership?.Status,
                ContactPhone = venue.ContactPhone,
                WebsiteUrl = venue.WebsiteUrl,
                PrimaryImageUrl = primaryImg,
                Rating = venue.ReviewCount > 0 ? (double)venue.AverageRating : 4.8,
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                InsideNow = insideNow,
                CurrentOccupancy = insideNow,
                ShowPublicOccupancy = venue.Policy?.ShowPublicOccupancy ?? true,
                CanViewExactOccupancy = true,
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
                Images = venue.Images.OrderBy(i => i.SortOrder).Select(i => new VenueImageDto
                {
                    Id = i.Id,
                    VenueId = i.VenueId,
                    Url = i.Url,
                    IsPrimary = i.IsPrimary,
                    SortOrder = i.SortOrder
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
                }).ToList(),
                OperatingHours = venue.OperatingHours
                    .OrderBy(h => h.DayOfWeek)
                    .Select(MapOperatingHourDto)
                    .ToList(),
                ExternalBookingLinks = venue.ExternalBookingLinks
                    .OrderByDescending(l => l.IsVerified)
                    .ThenBy(l => l.Id)
                    .Select(MapExternalLinkDto)
                    .ToList()
            };
        }

        public async Task<VenueImageDto> AddVenueImageAsync(int venueId, VenueImageDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            if (dto.IsPrimary)
            {
                var existingImages = await _context.VenueImages
                    .Where(i => i.VenueId == venueId && i.IsPrimary)
                    .ToListAsync();

                foreach (var img in existingImages)
                {
                    img.IsPrimary = false;
                }
            }

            var image = new VenueImage
            {
                VenueId = venueId,
                Url = dto.Url.Trim(),
                IsPrimary = dto.IsPrimary,
                SortOrder = dto.SortOrder,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueImages.AddAsync(image);
            await _context.SaveChangesAsync();

            dto.Id = image.Id;
            dto.VenueId = image.VenueId;
            return dto;
        }

        public async Task<bool> RemoveVenueImageAsync(int imageId)
        {
            var image = await _context.VenueImages
                .FirstOrDefaultAsync(i => i.Id == imageId);

            if (image == null)
                return false;

            _context.VenueImages.Remove(image);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenuePolicyDto?> GetVenuePolicyAsync(int venueId)
        {
            var policy = await _context.VenuePolicies
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            return policy == null ? null : MapPolicyDto(policy);
        }

        public async Task<VenuePolicyDto> UpdateVenuePolicyAsync(int venueId, VenuePolicyDto dto)
        {
            ValidateRefundPolicy(dto);

            var policy = await _context.VenuePolicies
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            object? oldValues = null;

            if (policy == null)
            {
                policy = new VenuePolicy
                {
                    VenueId = venueId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.UserId
                };
                await _context.VenuePolicies.AddAsync(policy);
            }
            else
            {
                oldValues = MapPolicyDto(policy);
                policy.UpdatedAt = DateTime.UtcNow;
                policy.UpdatedBy = _currentUser.UserId;
            }

            policy.CancellationCutoffMinutes = dto.CancellationCutoffMinutes;
            policy.MaxPartySize = dto.MaxPartySize;
            policy.RequiresPayment = dto.RequiresPayment;
            policy.HoldMinutes = dto.HoldMinutes;
            policy.WaitingListOfferMinutes = dto.WaitingListOfferMinutes;
            policy.AllowReviews = dto.AllowReviews;
            policy.ShowPublicOccupancy = dto.ShowPublicOccupancy;
            policy.RefundPolicyType = dto.RefundPolicyType;
            policy.FullRefundCutoffMinutes = dto.RefundPolicyType == RefundPolicyType.None
                ? null
                : dto.FullRefundCutoffMinutes;
            policy.PartialRefundPercent = dto.RefundPolicyType == RefundPolicyType.Tiered
                ? dto.PartialRefundPercent
                : null;

            await _context.SaveChangesAsync();

            var result = MapPolicyDto(policy);

            // AuditLog: venue policy changes (V2 list).
            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.VenuePolicyUpdated,
                EntityType = nameof(VenuePolicy),
                EntityId = venueId.ToString(),
                VenueId = venueId,
                OldValues = oldValues,
                NewValues = result
            });

            return result;
        }

        public async Task<List<VenueDto>> GetVenuesByOwnerAsync(int ownerId)
        {
            var venues = await _context.Venues
                .AsNoTracking()
                .Include(v => v.Images)
                .Where(v => v.OwnerId == ownerId)
                .OrderBy(v => v.Id)
                .ToListAsync();

            return venues.Select(v => MapToDto(
                v,
                v.Images.FirstOrDefault(i => i.IsPrimary)?.Url ?? v.Images.FirstOrDefault()?.Url
            )).ToList();
        }

        public async Task<bool> PublishVenueAsync(int venueId, int ownerId)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId && v.OwnerId == ownerId);

            if (venue == null)
                return false;

            venue.Status = VenueStatus.Published;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueDashboardStatsDto> GetVenueDashboardStatsAsync(int venueId)
        {
            var todayStart = DateTime.UtcNow.Date;
            var tomorrowStart = todayStart.AddDays(1);

            // Every number comes from the interface of the module that owns the data.
            var insideNow = await _occupancy.GetCurrentOccupancyAsync(venueId);

            var visitStats = await _visits.Value.GetVisitStatsAsync(venueId, todayStart, tomorrowStart);
            var bookingStats = await _bookings.Value.GetBookingStatsAsync(venueId, todayStart, tomorrowStart);
            var revenue = await _payments.Value.GetRevenueAsync(venueId, todayStart, tomorrowStart);

            return new VenueDashboardStatsDto
            {
                InsideNow = insideNow,
                VisitorsToday = (int)Math.Round(visitStats.TotalVisits * visitStats.AveragePartySize),
                BookingsToday = bookingStats.ConfirmedBookings + bookingStats.CompletedBookings,
                RevenueToday = revenue.TotalRevenue
            };
        }

        // Member 4 (ReviewService) computes the summary from its own tables and writes it here.
        public async Task<bool> UpdateVenueRatingAsync(int venueId, decimal averageRating, int reviewCount)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            venue.AverageRating = Math.Clamp(Math.Round(averageRating, 2), 0m, 5m);
            venue.ReviewCount = Math.Max(0, reviewCount);
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenueOperatingHourDto> AddOperatingHourAsync(int venueId, VenueOperatingHourDto dto)
        {
            if (!dto.IsClosed && dto.CloseTime <= dto.OpenTime)
                throw new ArgumentException("Close time must be later than open time.");

            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var existing = await _context.VenueOperatingHours
                .FirstOrDefaultAsync(h => h.VenueId == venueId && h.DayOfWeek == dto.DayOfWeek);

            if (existing != null)
            {
                existing.OpenTime = dto.OpenTime;
                existing.CloseTime = dto.CloseTime;
                existing.IsClosed = dto.IsClosed;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.UpdatedBy = _currentUser.UserId;
                await _context.SaveChangesAsync();
                return MapOperatingHourDto(existing);
            }

            var entity = new VenueOperatingHour
            {
                VenueId = venueId,
                DayOfWeek = dto.DayOfWeek,
                OpenTime = dto.OpenTime,
                CloseTime = dto.CloseTime,
                IsClosed = dto.IsClosed,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueOperatingHours.AddAsync(entity);
            await _context.SaveChangesAsync();
            return MapOperatingHourDto(entity);
        }

        public async Task<VenueOperatingHourDto?> UpdateOperatingHourAsync(int operatingHourId, VenueOperatingHourDto dto)
        {
            if (!dto.IsClosed && dto.CloseTime <= dto.OpenTime)
                throw new ArgumentException("Close time must be later than open time.");

            var existing = await _context.VenueOperatingHours
                .FirstOrDefaultAsync(h => h.Id == operatingHourId);

            if (existing == null)
                return null;

            existing.DayOfWeek = dto.DayOfWeek;
            existing.OpenTime = dto.OpenTime;
            existing.CloseTime = dto.CloseTime;
            existing.IsClosed = dto.IsClosed;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapOperatingHourDto(existing);
        }

        public async Task<List<VenueOperatingHourDto>> GetOperatingHoursAsync(int venueId)
        {
            return await _context.VenueOperatingHours
                .AsNoTracking()
                .Where(h => h.VenueId == venueId)
                .OrderBy(h => h.DayOfWeek)
                .Select(h => new VenueOperatingHourDto
                {
                    Id = h.Id,
                    VenueId = h.VenueId,
                    DayOfWeek = h.DayOfWeek,
                    OpenTime = h.OpenTime,
                    CloseTime = h.CloseTime,
                    IsClosed = h.IsClosed
                })
                .ToListAsync();
        }

        public async Task<ExternalBookingLinkDto> AddExternalBookingLinkAsync(int venueId, ExternalBookingLinkDto dto)
        {
            var venueExists = await _context.Venues.AnyAsync(v => v.Id == venueId);
            if (!venueExists)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var link = new VenueExternalBookingLink
            {
                VenueId = venueId,
                Url = dto.Url.Trim(),
                Label = dto.Label?.Trim(),
                IsVerified = dto.IsVerified,
                VerifiedByUserId = dto.IsVerified ? _currentUser.UserId : null,
                VerifiedAt = dto.IsVerified ? DateTime.UtcNow : null,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.UserId
            };

            await _context.VenueExternalBookingLinks.AddAsync(link);
            await _context.SaveChangesAsync();
            return MapExternalLinkDto(link);
        }

        public async Task<ExternalBookingLinkDto?> UpdateExternalBookingLinkAsync(int linkId, ExternalBookingLinkDto dto)
        {
            var link = await _context.VenueExternalBookingLinks
                .FirstOrDefaultAsync(l => l.Id == linkId);

            if (link == null)
                return null;

            link.Url = dto.Url.Trim();
            link.Label = dto.Label?.Trim();
            link.IsActive = dto.IsActive;
            link.UpdatedAt = DateTime.UtcNow;
            link.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return MapExternalLinkDto(link);
        }

        public async Task<bool> VerifyExternalBookingLinkAsync(int linkId, bool isVerified)
        {
            var link = await _context.VenueExternalBookingLinks
                .FirstOrDefaultAsync(l => l.Id == linkId);

            if (link == null)
                return false;

            link.IsVerified = isVerified;
            link.VerifiedByUserId = isVerified ? _currentUser.UserId : null;
            link.VerifiedAt = isVerified ? DateTime.UtcNow : null;
            link.UpdatedAt = DateTime.UtcNow;
            link.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<VenuePartnershipDto?> GetVenuePartnershipAsync(int venueId)
        {
            var partnership = await _context.VenuePartnerships
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            return partnership == null ? null : MapPartnershipDto(partnership);
        }

        public async Task<VenuePartnershipDto> SaveVenuePartnershipAsync(int venueId, VenuePartnershipDto dto)
        {
            var venue = await _context.Venues
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                throw new InvalidOperationException($"Venue with ID {venueId} does not exist.");

            var partnership = await _context.VenuePartnerships
                .FirstOrDefaultAsync(p => p.VenueId == venueId);

            var oldPartnership = partnership == null
                ? null
                : new { partnership.Status, partnership.CommissionPercent, partnership.ServiceFee };

            if (partnership == null)
            {
                partnership = new VenuePartnership
                {
                    VenueId = venueId,
                    Status = dto.Status,
                    CommissionPercent = dto.CommissionPercent,
                    ServiceFee = dto.ServiceFee,
                    AgreementStartDate = dto.AgreementStartDate,
                    AgreementEndDate = dto.AgreementEndDate,
                    Notes = dto.Notes?.Trim(),
                    ManagedByUserId = _currentUser.UserId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.UserId
                };
                await _context.VenuePartnerships.AddAsync(partnership);
            }
            else
            {
                partnership.Status = dto.Status;
                partnership.CommissionPercent = dto.CommissionPercent;
                partnership.ServiceFee = dto.ServiceFee;
                partnership.AgreementStartDate = dto.AgreementStartDate;
                partnership.AgreementEndDate = dto.AgreementEndDate;
                partnership.Notes = dto.Notes?.Trim();
                partnership.ManagedByUserId = _currentUser.UserId;
                partnership.UpdatedAt = DateTime.UtcNow;
                partnership.UpdatedBy = _currentUser.UserId;
            }

            venue.IsContracted = dto.Status == PartnershipStatus.Active;
            venue.UpdatedAt = DateTime.UtcNow;
            venue.UpdatedBy = _currentUser.UserId;

            await _context.SaveChangesAsync();

            // AuditLog: partnership status / commission changes (V2 list).
            if (oldPartnership == null || oldPartnership.Status != partnership.Status)
            {
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.PartnershipStatusChanged,
                    EntityType = nameof(VenuePartnership),
                    EntityId = venueId.ToString(),
                    VenueId = venueId,
                    OldValues = oldPartnership,
                    NewValues = new { partnership.Status, partnership.CommissionPercent, partnership.ServiceFee }
                });
            }

            if (oldPartnership == null || oldPartnership.CommissionPercent != partnership.CommissionPercent ||
                oldPartnership.ServiceFee != partnership.ServiceFee)
            {
                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.PartnershipCommissionChanged,
                    EntityType = nameof(VenuePartnership),
                    EntityId = venueId.ToString(),
                    VenueId = venueId,
                    OldValues = oldPartnership,
                    NewValues = new { partnership.Status, partnership.CommissionPercent, partnership.ServiceFee }
                });
            }

            return MapPartnershipDto(partnership);
        }

        private static VenueDto MapToDto(Venue venue, string? primaryImageUrl = null)
        {
            return new VenueDto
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
                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount,
                PrimaryImageUrl = primaryImageUrl,
                CreatedAt = venue.CreatedAt
            };
        }

        private static VenuePolicyDto MapPolicyDto(VenuePolicy policy) => new()
        {
            VenueId = policy.VenueId,
            CancellationCutoffMinutes = policy.CancellationCutoffMinutes,
            MaxPartySize = policy.MaxPartySize,
            RequiresPayment = policy.RequiresPayment,
            HoldMinutes = policy.HoldMinutes,
            WaitingListOfferMinutes = policy.WaitingListOfferMinutes,
            AllowReviews = policy.AllowReviews,
            ShowPublicOccupancy = policy.ShowPublicOccupancy,
            RefundPolicyType = policy.RefundPolicyType,
            FullRefundCutoffMinutes = policy.FullRefundCutoffMinutes,
            PartialRefundPercent = policy.PartialRefundPercent
        };

        private static void ValidateRefundPolicy(VenuePolicyDto dto)
        {
            if (dto.FullRefundCutoffMinutes.HasValue && dto.FullRefundCutoffMinutes.Value < 0)
                throw new ArgumentException("Full refund cutoff minutes cannot be negative.");

            if (dto.PartialRefundPercent.HasValue && (dto.PartialRefundPercent.Value < 0m || dto.PartialRefundPercent.Value > 100m))
                throw new ArgumentException("Partial refund percent must be between 0 and 100.");

            if (dto.RefundPolicyType == RefundPolicyType.Full && !dto.FullRefundCutoffMinutes.HasValue)
                throw new ArgumentException("Full refund policy requires specifying full refund cutoff minutes.");

            if (dto.RefundPolicyType == RefundPolicyType.Tiered)
            {
                if (!dto.FullRefundCutoffMinutes.HasValue)
                    throw new ArgumentException("Tiered refund policy requires specifying full refund cutoff minutes.");
                if (!dto.PartialRefundPercent.HasValue)
                    throw new ArgumentException("Tiered refund policy requires specifying partial refund percentage.");
            }
        }

        private static VenueOperatingHourDto MapOperatingHourDto(VenueOperatingHour hour) => new()
        {
            Id = hour.Id,
            VenueId = hour.VenueId,
            DayOfWeek = hour.DayOfWeek,
            OpenTime = hour.OpenTime,
            CloseTime = hour.CloseTime,
            IsClosed = hour.IsClosed
        };

        private static ExternalBookingLinkDto MapExternalLinkDto(VenueExternalBookingLink link) => new()
        {
            Id = link.Id,
            VenueId = link.VenueId,
            Url = link.Url,
            Label = link.Label,
            IsVerified = link.IsVerified,
            VerifiedByUserId = link.VerifiedByUserId,
            VerifiedAt = link.VerifiedAt,
            IsActive = link.IsActive
        };

        private static VenuePartnershipDto MapPartnershipDto(VenuePartnership partnership) => new()
        {
            Id = partnership.Id,
            VenueId = partnership.VenueId,
            Status = partnership.Status,
            CommissionPercent = partnership.CommissionPercent,
            ServiceFee = partnership.ServiceFee,
            AgreementStartDate = partnership.AgreementStartDate,
            AgreementEndDate = partnership.AgreementEndDate,
            Notes = partnership.Notes,
            ManagedByUserId = partnership.ManagedByUserId
        };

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
    }
}
