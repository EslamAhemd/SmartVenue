using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Venue;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Identity;
using SmartVenue.Business.Interfaces.Venues;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;

namespace SmartVenue.Business.Services.Identity
{
    public class VenueOnboardingService : IVenueOnboardingService
    {
        private const int MaxOpenRequestsPerUser = 3;

        // Statuses from which a request can still be reviewed / approved / rejected.
        private static readonly VenueJoinRequestStatus[] OpenStatuses =
        {
            VenueJoinRequestStatus.PendingReview,
            VenueJoinRequestStatus.UnderReview,
            VenueJoinRequestStatus.NeedsMoreInformation
        };

        private static readonly Expression<Func<VenueJoinRequest, VenueJoinRequestDto>> ToDto = r => new VenueJoinRequestDto
        {
            Id = r.Id,
            RequesterId = r.RequesterId,
            RequesterName = r.Requester.FullName,
            RequesterEmail = r.Requester.Email ?? string.Empty,
            VenueName = r.VenueName,
            VenueType = r.VenueType,
            Address = r.Address,
            City = r.City,
            ApproxCapacity = r.ApproxCapacity,
            Description = r.Description,
            ContactPhone = r.ContactPhone,
            WebsiteUrl = r.WebsiteUrl,
            Status = r.Status,
            ReviewedByUserId = r.ReviewedByUserId,
            ReviewNote = r.ReviewNote,
            CreatedVenueId = r.CreatedVenueId,
            CreatedAt = r.CreatedAt,
            ReviewedAt = r.ReviewedAt
        };

        private readonly IAppDbContext _db;
        private readonly IVenueManagementService _venues;   // Member 1
        private readonly IIdentityService _identity;
        private readonly IAuditService _audit;                // V2

        public VenueOnboardingService(
            IAppDbContext db,
            IVenueManagementService venues,
            IIdentityService identity,
            IAuditService audit)
        {
            _db = db;
            _venues = venues;
            _identity = identity;
            _audit = audit;
        }

        public async Task<VenueJoinRequestResultDto> SubmitVenueJoinRequestAsync(
            int requesterId, SubmitVenueJoinRequestDto dto, CancellationToken ct = default)
        {
            var userExists = await _db.ApplicationUsers.AsNoTracking()
                .AnyAsync(u => u.Id == requesterId && u.IsActive, ct);
            if (!userExists)
                return VenueJoinRequestResultDto.Failure("User not found or disabled.");

            var openCount = await _db.VenueJoinRequests.CountAsync(r =>
                r.RequesterId == requesterId &&
                (r.Status == VenueJoinRequestStatus.PendingReview ||
                 r.Status == VenueJoinRequestStatus.UnderReview), ct);
            if (openCount >= MaxOpenRequestsPerUser)
                return VenueJoinRequestResultDto.Failure(
                    $"You already have {MaxOpenRequestsPerUser} requests waiting for review.");

            var entity = new VenueJoinRequest
            {
                RequesterId = requesterId,
                VenueName = dto.VenueName.Trim(),
                VenueType = dto.VenueType,
                Address = dto.Address.Trim(),
                City = dto.City.Trim(),
                ApproxCapacity = dto.ApproxCapacity,
                Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                ContactPhone = dto.ContactPhone.Trim(),
                WebsiteUrl = string.IsNullOrWhiteSpace(dto.WebsiteUrl) ? null : dto.WebsiteUrl.Trim(),
                Status = VenueJoinRequestStatus.PendingReview
            };

            _db.VenueJoinRequests.Add(entity);
            await _db.SaveChangesAsync(ct);

            return VenueJoinRequestResultDto.Success(await GetVenueJoinRequestByIdAsync(entity.Id, ct));
        }

        public async Task<IReadOnlyList<VenueJoinRequestDto>> GetVenueJoinRequestsAsync(
            VenueJoinRequestStatus? status = null, int? requesterId = null, CancellationToken ct = default)
        {
            var query = _db.VenueJoinRequests.AsNoTracking().AsQueryable();

            if (status.HasValue) query = query.Where(r => r.Status == status.Value);
            if (requesterId.HasValue) query = query.Where(r => r.RequesterId == requesterId.Value);

            return await query
                .OrderByDescending(r => r.CreatedAt)
                .Take(200)
                .Select(ToDto)
                .ToListAsync(ct);
        }

        public Task<VenueJoinRequestDto?> GetVenueJoinRequestByIdAsync(int requestId, CancellationToken ct = default)
            => _db.VenueJoinRequests.AsNoTracking()
                .Where(r => r.Id == requestId)
                .Select(ToDto)
                .FirstOrDefaultAsync(ct);

        public async Task<VenueJoinRequestResultDto> ReviewVenueJoinRequestAsync(
            int requestId, int reviewerId, ReviewVenueJoinRequestDto dto, CancellationToken ct = default)
        {
            if (dto.Status != VenueJoinRequestStatus.UnderReview &&
                dto.Status != VenueJoinRequestStatus.NeedsMoreInformation)
                return VenueJoinRequestResultDto.Failure(
                    "Review can only set UnderReview or NeedsMoreInformation. Use Approve / Reject to finish a request.");

            if (dto.Status == VenueJoinRequestStatus.NeedsMoreInformation &&
                string.IsNullOrWhiteSpace(dto.Note))
                return VenueJoinRequestResultDto.Failure("Tell the requester what information is missing.");

            var request = await _db.VenueJoinRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (request is null)
                return VenueJoinRequestResultDto.Failure("Request not found.");
            if (!OpenStatuses.Contains(request.Status))
                return VenueJoinRequestResultDto.Failure($"This request is already {request.Status}.");

            request.Status = dto.Status;
            request.ReviewedByUserId = reviewerId;
            request.ReviewNote = string.IsNullOrWhiteSpace(dto.Note) ? request.ReviewNote : dto.Note.Trim();
            request.ReviewedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            return VenueJoinRequestResultDto.Success(await GetVenueJoinRequestByIdAsync(requestId, ct));
        }

        public async Task<VenueJoinRequestResultDto> RejectVenueJoinRequestAsync(
            int requestId, int reviewerId, string note, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(note))
                return VenueJoinRequestResultDto.Failure("A reason is required to reject a request.");

            var before = await _db.VenueJoinRequests.AsNoTracking()
                .Where(r => r.Id == requestId)
                .Select(r => (VenueJoinRequestStatus?)r.Status)
                .FirstOrDefaultAsync(ct);

            // The claim and its audit row commit together.
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var claimed = await ClaimAsync(requestId, reviewerId, VenueJoinRequestStatus.Rejected, note.Trim(), ct);
            if (!claimed)
                return await NotOpenFailureAsync(requestId, ct);   // tx disposed => rolled back

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                ActorUserId = reviewerId,
                Action = AuditActions.JoinRequestRejected,
                EntityType = nameof(VenueJoinRequest),
                EntityId = requestId.ToString(),
                OldValues = new { Status = before },
                NewValues = new { Status = VenueJoinRequestStatus.Rejected, Note = note.Trim() }
            }, ct);

            await tx.CommitAsync(ct);

            return VenueJoinRequestResultDto.Success(await GetVenueJoinRequestByIdAsync(requestId, ct));
        }

        public async Task<VenueJoinRequestResultDto> ApproveVenueJoinRequestAsync(
            int requestId, int reviewerId, string? note = null, CancellationToken ct = default)
        {
            var request = await _db.VenueJoinRequests.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (request is null)
                return VenueJoinRequestResultDto.Failure("Request not found.");
            if (!OpenStatuses.Contains(request.Status))
                return VenueJoinRequestResultDto.Failure($"This request is already {request.Status}.");

            // Everything below is one unit: if the venue or the role fails, the request stays open.
            // Note: UserManager and IVenueManagementService share this scoped DbContext, so they join the transaction.
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // Atomic claim: only one admin can move the request out of an open status.
            var claimed = await ClaimAsync(requestId, reviewerId, VenueJoinRequestStatus.Approved,
                string.IsNullOrWhiteSpace(note) ? null : note.Trim(), ct);
            if (!claimed)
                return await NotOpenFailureAsync(requestId, ct);   // tx disposed => rolled back

            var venue = await _venues.CreateVenueAsync(new CreateVenueDto
            {
                Name = request.VenueName,
                Description = request.Description,
                VenueType = request.VenueType,
                Address = request.Address,
                City = request.City,
                TotalCapacity = request.ApproxCapacity,
                OwnerId = request.RequesterId
            });

            var role = await _identity.AssignRoleAsync(request.RequesterId, AppRoles.VenueOwner, ct);
            if (!role.Succeeded)
                return VenueJoinRequestResultDto.Failure(role.Errors);   // tx disposed => rolled back

            await _db.VenueJoinRequests
                .Where(r => r.Id == requestId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedVenueId, (int?)venue.Id), ct);

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                ActorUserId = reviewerId,
                Action = AuditActions.JoinRequestApproved,
                EntityType = nameof(VenueJoinRequest),
                EntityId = requestId.ToString(),
                VenueId = venue.Id,
                OldValues = new { Status = request.Status },
                NewValues = new
                {
                    Status = VenueJoinRequestStatus.Approved,
                    VenueId = venue.Id,
                    OwnerUserId = request.RequesterId,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
                }
            }, ct);

            await tx.CommitAsync(ct);

            return VenueJoinRequestResultDto.Success(await GetVenueJoinRequestByIdAsync(requestId, ct));
        }

        /// <summary>Moves an open request to a final status in a single UPDATE (no read-then-write race).</summary>
        private async Task<bool> ClaimAsync(
            int requestId, int reviewerId, VenueJoinRequestStatus newStatus, string? note, CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            var rows = await _db.VenueJoinRequests
                .Where(r => r.Id == requestId && OpenStatuses.Contains(r.Status))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, newStatus)
                    .SetProperty(r => r.ReviewedByUserId, (int?)reviewerId)
                    .SetProperty(r => r.ReviewedAt, (DateTime?)now)
                    .SetProperty(r => r.ReviewNote, note)
                    .SetProperty(r => r.UpdatedAt, (DateTime?)now)
                    .SetProperty(r => r.UpdatedBy, (int?)reviewerId), ct);

            return rows == 1;
        }

        private async Task<VenueJoinRequestResultDto> NotOpenFailureAsync(int requestId, CancellationToken ct)
        {
            var status = await _db.VenueJoinRequests.AsNoTracking()
                .Where(r => r.Id == requestId)
                .Select(r => (VenueJoinRequestStatus?)r.Status)
                .FirstOrDefaultAsync(ct);

            return status is null
                ? VenueJoinRequestResultDto.Failure("Request not found.")
                : VenueJoinRequestResultDto.Failure($"This request is already {status}.");
        }
    }
}
