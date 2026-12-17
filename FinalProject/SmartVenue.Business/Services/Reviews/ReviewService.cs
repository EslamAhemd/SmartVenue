using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Reviews;
using SmartVenue.Business.Entities.Reviews;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Reviews;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Services.Reviews
{
    public class ReviewService : IReviewService
    {
        private const int FallbackEditWindowDays = 7;

        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueManagementService _venueManagementService;
        private readonly IVenueCatalogService _venueCatalog;
        private readonly IVisitService _visitService;
        private readonly IPlatformSettingsReader _settings;

        public ReviewService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IVenueManagementService venueManagementService,
            IVenueCatalogService venueCatalog,
            IVisitService visitService,
            IPlatformSettingsReader settings)
        {
            _context = context;
            _currentUser = currentUser;
            _venueManagementService = venueManagementService;
            _venueCatalog = venueCatalog;
            _visitService = visitService;
            _settings = settings;
        }

        public async Task<ReviewDto> CreateReviewAsync(CreateReviewDto dto)
        {
            var userId = RequireUserId();
            ValidateReview(dto.Rating, dto.Comment);

            var venuePolicy = await _venueCatalog.GetVenuePolicyAsync(dto.VenueId);

            if (venuePolicy == null)
                throw new Exception("Venue not found.");

            if (!venuePolicy.AllowReviews)
                throw new Exception("Reviews are disabled for this venue.");

            // Access contract: the visit must be Completed and belong to this customer and venue.
            if (!await _visitService.HasCompletedVisitAsync(
                    userId, dto.VenueId, dto.VisitId))
                throw new Exception(
                    "You can only review a venue after a completed visit.");

            var alreadyReviewed = await _context.Reviews.AnyAsync(r =>
                r.CustomerId == userId &&
                r.VenueId == dto.VenueId &&
                r.Status != ReviewStatus.Removed);

            if (alreadyReviewed)
                throw new Exception("You have already reviewed this venue.");

            var visitUsed = await _context.Reviews
                .AnyAsync(r => r.VisitId == dto.VisitId);

            if (visitUsed)
                throw new Exception("This visit has already been reviewed.");

            var review = new Review
            {
                VenueId = dto.VenueId,
                CustomerId = userId,
                VisitId = dto.VisitId,
                Rating = dto.Rating,
                Comment = dto.Comment?.Trim(),
                Status = ReviewStatus.Published
            };

            await _context.Reviews.AddAsync(review);
            await _context.SaveChangesAsync();
            await RefreshVenueRatingAsync(dto.VenueId);
            return await MapAsync(review);
        }

        public async Task<ReviewDto> UpdateReviewAsync(UpdateReviewDto dto)
        {
            var userId = RequireUserId();
            ValidateReview(dto.Rating, dto.Comment);

            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.Id == dto.ReviewId);

            if (review == null)
                throw new Exception("Review not found.");

            if (review.CustomerId != userId)
                throw new UnauthorizedAccessException(
                    "You can only edit your own review.");

            if (review.Status != ReviewStatus.Published)
                throw new Exception("This review can no longer be edited.");

            var editWindowDays = await _settings.GetIntAsync(
                PlatformSettingKeys.ReviewEditWindowDays, FallbackEditWindowDays);

            if (DateTime.UtcNow > review.CreatedAt.AddDays(editWindowDays))
                throw new Exception("The edit window for this review has ended.");

            review.Rating = dto.Rating;
            review.Comment = dto.Comment?.Trim();
            review.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await RefreshVenueRatingAsync(review.VenueId);
            return await MapAsync(review);
        }

        public async Task<List<ReviewDto>> GetVenueReviewsAsync(int venueId)
        {
            var rows = await (
                from r in _context.Reviews.AsNoTracking()
                join u in _context.ApplicationUsers.AsNoTracking()
                    on r.CustomerId equals u.Id
                where r.VenueId == venueId &&
                      r.Status == ReviewStatus.Published
                orderby r.CreatedAt descending
                select new { Review = r, u.FullName })
                .ToListAsync();

            return rows.Select(x => MapReview(x.Review, x.FullName)).ToList();
        }

        public async Task<ReviewReportDto> ReportReviewAsync(ReviewReportDto dto)
        {
            var userId = RequireUserId();

            if (string.IsNullOrWhiteSpace(dto.Reason))
                throw new Exception("Reason is required.");

            var review = await _context.Reviews
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == dto.ReviewId);

            if (review == null || review.Status != ReviewStatus.Published)
                throw new Exception("Review not found.");

            if (review.CustomerId == userId)
                throw new Exception("You cannot report your own review.");

            var alreadyReported = await _context.ReviewReports.AnyAsync(r =>
                r.ReviewId == dto.ReviewId && r.ReporterId == userId);

            if (alreadyReported)
                throw new Exception("You have already reported this review.");

            var report = new ReviewReport
            {
                ReviewId = dto.ReviewId,
                ReporterId = userId,
                Reason = dto.Reason.Trim(),
                Details = dto.Details?.Trim(),
                Status = ReportStatus.Open
            };

            await _context.ReviewReports.AddAsync(report);
            await _context.SaveChangesAsync();

            return new ReviewReportDto
            {
                Id = report.Id,
                ReviewId = report.ReviewId,
                ReporterId = report.ReporterId,
                Reason = report.Reason,
                Details = report.Details,
                Status = report.Status.ToString(),
                CreatedAt = report.CreatedAt
            };
        }

        // Hidden and removed reviews are not part of the average.
        public async Task<ReviewRatingSummaryDto> GetVenueRatingSummaryAsync(
            int venueId)
        {
            var ratings = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.VenueId == venueId &&
                            r.Status == ReviewStatus.Published)
                .Select(r => r.Rating)
                .ToListAsync();

            return new ReviewRatingSummaryDto
            {
                VenueId = venueId,
                ReviewCount = ratings.Count,
                AverageRating = ratings.Count == 0
                    ? 0
                    : Math.Round(ratings.Average(x => (double)x), 1),
                StarCounts = Enumerable.Range(1, 5)
                    .ToDictionary(s => s, s => ratings.Count(x => x == s))
            };
        }

        // ---------------- helpers ----------------

        private int RequireUserId()
        {
            var userId = _currentUser.UserId;
            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");
            return userId.Value;
        }

        private static void ValidateReview(int rating, string? comment)
        {
            if (rating < 1 || rating > 5)
                throw new Exception("Rating must be between 1 and 5.");

            if (comment != null && comment.Length > 1000)
                throw new Exception("Comment is too long (max 1000 characters).");
        }

        // ReviewService computes the summary from its own table and writes it through the Venues interface.
        private async Task RefreshVenueRatingAsync(int venueId)
        {
            var summary = await GetVenueRatingSummaryAsync(venueId);

            await _venueManagementService.UpdateVenueRatingAsync(
                venueId,
                (decimal)summary.AverageRating,
                summary.ReviewCount);
        }

        // ---------------- admin contract ----------------

        public async Task<IReadOnlyList<ReportedReviewDto>> GetReportedReviewsAsync(
            ReportStatus? status = null,
            CancellationToken ct = default)
        {
            var query = _context.ReviewReports.AsNoTracking().AsQueryable();

            if (status.HasValue)
                query = query.Where(r => r.Status == status.Value);

            return await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReportedReviewDto
                {
                    ReportId = r.Id,
                    ReviewId = r.ReviewId,
                    VenueId = r.Review.VenueId,
                    VenueName = r.Review.Venue.Name,
                    Rating = r.Review.Rating,
                    Comment = r.Review.Comment,
                    ReviewStatus = r.Review.Status,
                    Reason = r.Reason,
                    Details = r.Details,
                    ReportStatus = r.Status,
                    ReportedAt = r.CreatedAt
                })
                .ToListAsync(ct);
        }

        public async Task<ReviewReportResolutionDto> ResolveReviewReportAsync(
            int reportId,
            ResolveReviewReportDto dto,
            int resolvedByUserId,
            CancellationToken ct = default)
        {
            var report = await _context.ReviewReports
                .Include(r => r.Review)
                .FirstOrDefaultAsync(r => r.Id == reportId, ct)
                ?? throw new InvalidOperationException("Report not found.");

            if (report.Status != ReportStatus.Open)
                throw new InvalidOperationException("This report is already resolved.");

            if (dto.NewReviewStatus == ReviewStatus.Published)
                throw new InvalidOperationException("Use Hidden or Removed, or leave empty to dismiss the report.");

            var now = DateTime.UtcNow;

            report.ResolvedByUserId = resolvedByUserId;
            report.ResolutionNote = dto.ResolutionNote?.Trim();
            report.ResolvedAt = now;
            report.UpdatedAt = now;

            if (dto.NewReviewStatus.HasValue)
            {
                report.Status = ReportStatus.ActionTaken;
                report.Review.Status = dto.NewReviewStatus.Value;
                report.Review.ModeratedByUserId = resolvedByUserId;
                report.Review.UpdatedAt = now;
            }
            else
            {
                report.Status = ReportStatus.Dismissed;
            }

            await _context.SaveChangesAsync(ct);

            // Hidden / removed reviews leave the average.
            await RefreshVenueRatingAsync(report.Review.VenueId);

            return new ReviewReportResolutionDto
            {
                ReportId = report.Id,
                ReviewId = report.ReviewId,
                VenueId = report.Review.VenueId,
                ReviewStatus = report.Review.Status,
                ReportStatus = report.Status
            };
        }

        private async Task<ReviewDto> MapAsync(Review review)
        {
            var name = await _context.ApplicationUsers
                .AsNoTracking()
                .Where(u => u.Id == review.CustomerId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync() ?? string.Empty;

            return MapReview(review, name);
        }

        private static ReviewDto MapReview(Review r, string customerName)
        {
            return new ReviewDto
            {
                Id = r.Id,
                VenueId = r.VenueId,
                CustomerId = r.CustomerId,
                CustomerName = customerName,
                Rating = r.Rating,
                Comment = r.Comment,
                Status = r.Status.ToString(),
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt
            };
        }
    }
}
