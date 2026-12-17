using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces.Identity
{
    public interface IVenueOnboardingService
    {
        Task<VenueJoinRequestResultDto> SubmitVenueJoinRequestAsync(
            int requesterId, SubmitVenueJoinRequestDto dto, CancellationToken ct = default);

        /// <summary>Admin: all requests (optionally by status). Customer: pass requesterId to list only theirs.</summary>
        Task<IReadOnlyList<VenueJoinRequestDto>> GetVenueJoinRequestsAsync(
            VenueJoinRequestStatus? status = null, int? requesterId = null, CancellationToken ct = default);

        Task<VenueJoinRequestDto?> GetVenueJoinRequestByIdAsync(int requestId, CancellationToken ct = default);

        Task<VenueJoinRequestResultDto> ReviewVenueJoinRequestAsync(
            int requestId, int reviewerId, ReviewVenueJoinRequestDto dto, CancellationToken ct = default);

        /// <summary>Creates the venue (via IVenueManagementService), grants VenueOwner, links CreatedVenueId - one transaction.</summary>
        Task<VenueJoinRequestResultDto> ApproveVenueJoinRequestAsync(
            int requestId, int reviewerId, string? note = null, CancellationToken ct = default);

        Task<VenueJoinRequestResultDto> RejectVenueJoinRequestAsync(
            int requestId, int reviewerId, string note, CancellationToken ct = default);
    }
}
