using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Common;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.Services.Administration
{
    public sealed partial class PlatformAdminService
    {
        /// <summary>Review reports with their review, venue name and status filter (through IReviewService).</summary>
        public Task<IReadOnlyList<ReportedReviewDto>> GetReportedReviewsAsync(
            ReportStatus? status = null, CancellationToken ct = default)
            => _reviews.GetReportedReviewsAsync(status, ct);

        /// <summary>
        /// ONE transaction: mark the report, hide/remove the review, recompute the venue rating
        /// (IReviewService -> IVenueManagementService.UpdateVenueRatingAsync), then write the AuditLog rows.
        /// </summary>
        public async Task<OperationResultDto> ResolveReviewReportAsync(
            int reportId, ResolveReviewReportDto dto, CancellationToken ct = default)
        {
            var adminId = _currentUser.UserId
                ?? throw new UnauthorizedAccessException("You must be logged in.");

            if (dto.NewReviewStatus == ReviewStatus.Published)
                return OperationResultDto.Failure("Use Hidden or Removed, or leave empty to dismiss the report.");

            await using var transaction = await _db.Database.BeginTransactionAsync(ct);

            try
            {
                var result = await _reviews.ResolveReviewReportAsync(reportId, dto, adminId, ct);

                if (result.ReportStatus == ReportStatus.ActionTaken)
                {
                    await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                    {
                        Action = result.ReviewStatus == ReviewStatus.Removed
                            ? AuditActions.ReviewRemoved
                            : AuditActions.ReviewHidden,
                        EntityType = "Review",
                        EntityId = result.ReviewId.ToString(),
                        VenueId = result.VenueId,
                        NewValues = new { result.ReviewStatus, dto.ResolutionNote },
                        ActorUserId = adminId
                    }, ct);
                }

                await _audit.CreateAuditLogAsync(new CreateAuditLogDto
                {
                    Action = AuditActions.ReviewReportResolved,
                    EntityType = "ReviewReport",
                    EntityId = result.ReportId.ToString(),
                    VenueId = result.VenueId,
                    NewValues = new { result.ReportStatus, dto.ResolutionNote },
                    ActorUserId = adminId
                }, ct);

                await transaction.CommitAsync(ct);
                return OperationResultDto.Success();
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync(ct);
                return OperationResultDto.Failure(ex.Message);
            }
            catch
            {
                await transaction.RollbackAsync(ct);
                throw;
            }
        }

        /// <summary>
        /// Owner dashboard = numbers from the owners' interfaces:
        /// IBookingService (bookings), IPaymentService (revenue), IVisitService (visits), IOccupancyService (now).
        /// </summary>
        public async Task<OwnerDashboardDto> GetOwnerDashboardAsync(
            int venueId, DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
        {
            var toUtc = to ?? DateTime.UtcNow;
            var fromUtc = from ?? toUtc.AddDays(-30);

            var venue = await _db.Venues.AsNoTracking()
                .Where(v => v.Id == venueId)
                .Select(v => new { v.Name, v.AverageRating, v.ReviewCount })
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Venue not found.");

            var bookings = await _bookings.GetBookingStatsAsync(venueId, fromUtc, toUtc);
            var revenue = await _payments.GetRevenueAsync(venueId, fromUtc, toUtc);
            var visits = await _visits.GetVisitStatsAsync(venueId, fromUtc, toUtc);
            var insideNow = await _occupancy.GetCurrentOccupancyAsync(venueId);

            return new OwnerDashboardDto
            {
                VenueId = venueId,
                VenueName = venue.Name,
                From = fromUtc,
                To = toUtc,

                TotalBookings = bookings.TotalBookings,
                ConfirmedBookings = bookings.ConfirmedBookings,
                CancelledBookings = bookings.CancelledBookings,
                ExpiredBookings = bookings.ExpiredBookings,
                NoShowBookings = bookings.NoShowBookings,
                WalkInBookings = bookings.WalkInBookings,

                TotalRevenue = revenue.TotalRevenue,
                CashRevenue = revenue.CashRevenue,
                SimulatedRevenue = revenue.SimulatedRevenue,

                TotalVisits = visits.TotalVisits,
                SubscriptionVisits = visits.SubscriptionVisits,
                AveragePartySize = visits.AveragePartySize,
                CurrentOccupancy = insideNow,

                AverageRating = venue.AverageRating,
                ReviewCount = venue.ReviewCount
            };
        }
    }
}
