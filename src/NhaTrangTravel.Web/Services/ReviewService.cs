using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Triển khai <see cref="IReviewService"/> dùng EF Core 8 với cơ chế upsert an toàn race condition (2601/2627).
/// </summary>
public sealed class ReviewService : IReviewService
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MaxCommentLength = 1000;

    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<ReviewService> _logger;

    public ReviewService(ApplicationDbContext dbContext, ILogger<ReviewService> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ReviewSubmitResult> CreateOrUpdateAsync(
        int placeId,
        int userId,
        int rating,
        string? comment,
        CancellationToken ct = default)
    {
        if (rating < MinRating || rating > MaxRating)
        {
            return new ReviewSubmitResult(
                ReviewSubmitStatus.InvalidRating,
                ErrorMessage: "Điểm đánh giá phải từ 1 đến 5 sao.");
        }

        var normalizedComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (normalizedComment is not null && normalizedComment.Length > MaxCommentLength)
        {
            return new ReviewSubmitResult(
                ReviewSubmitStatus.CommentTooLong,
                ErrorMessage: $"Nhận xét không được vượt quá {MaxCommentLength} ký tự.");
        }

        if (placeId <= 0 || userId <= 0)
        {
            return new ReviewSubmitResult(
                ReviewSubmitStatus.PlaceNotFound,
                ErrorMessage: "Địa điểm không tồn tại hoặc chưa được công khai.");
        }

        var isPublishedPlace = await _dbContext.Places
            .AsNoTracking()
            .AnyAsync(
                p => p.Id == placeId
                    && p.IsPublished
                    && p.ApprovalStatus == ApprovalStatuses.Approved,
                ct);

        if (!isPublishedPlace)
        {
            return new ReviewSubmitResult(
                ReviewSubmitStatus.PlaceNotFound,
                ErrorMessage: "Địa điểm không tồn tại hoặc chưa được công khai.");
        }

        var existing = await _dbContext.Reviews
            .FirstOrDefaultAsync(r => r.PlaceId == placeId && r.UserId == userId, ct);

        var nowUtc = DateTime.UtcNow;

        if (existing is not null)
        {
            existing.Rating = rating;
            existing.Comment = normalizedComment;
            existing.UpdatedAt = nowUtc;

            await _dbContext.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Updated review {ReviewId} for PlaceId={PlaceId} by UserId={UserId} with Rating={Rating}.",
                existing.Id,
                placeId,
                userId,
                rating);

            return new ReviewSubmitResult(ReviewSubmitStatus.Updated, existing);
        }

        var created = new Review
        {
            PlaceId = placeId,
            UserId = userId,
            Rating = rating,
            Comment = normalizedComment,
            CreatedAt = nowUtc
        };

        _dbContext.Reviews.Add(created);

        try
        {
            await _dbContext.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Created review {ReviewId} for PlaceId={PlaceId} by UserId={UserId} with Rating={Rating}.",
                created.Id,
                placeId,
                userId,
                rating);

            return new ReviewSubmitResult(ReviewSubmitStatus.Created, created);
        }
        catch (DbUpdateException ex) when (IsUniqueReviewConstraintViolation(ex))
        {
            // Race condition: hai request đồng thời từ cùng một user cho cùng một địa điểm có thể cùng
            // vượt qua truy vấn kiểm tra tồn tại và cùng đi vào nhánh INSERT, gây vi phạm UQ_Reviews_Place_User
            // (SQL Server error 2601 / 2627). Khi đó ta tách bản ghi vừa thêm khỏi ChangeTracker và thử lại
            // bằng nhánh UPDATE để đảm bảo idempotent, không trả về lỗi 500.
            _dbContext.Entry(created).State = EntityState.Detached;

            var concurrentReview = await _dbContext.Reviews
                .FirstOrDefaultAsync(r => r.PlaceId == placeId && r.UserId == userId, ct);

            if (concurrentReview is null)
            {
                throw;
            }

            concurrentReview.Rating = rating;
            concurrentReview.Comment = normalizedComment;
            concurrentReview.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Resolved concurrent review insert race by updating review {ReviewId} for PlaceId={PlaceId} by UserId={UserId} with Rating={Rating}.",
                concurrentReview.Id,
                placeId,
                userId,
                rating);

            return new ReviewSubmitResult(ReviewSubmitStatus.Updated, concurrentReview);
        }
    }

    public async Task<IReadOnlyList<PlaceReviewItem>> GetForPlaceAsync(
        int placeId,
        CancellationToken ct = default)
    {
        if (placeId <= 0)
        {
            return Array.Empty<PlaceReviewItem>();
        }

        var items = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => r.PlaceId == placeId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.PlaceId,
                r.UserId,
                r.User.FullName,
                r.User.Username,
                r.Rating,
                r.Comment,
                r.CreatedAt,
                r.UpdatedAt
            })
            .ToListAsync(ct);

        return items
            .Select(r => new PlaceReviewItem(
                r.Id,
                r.PlaceId,
                r.UserId,
                string.IsNullOrWhiteSpace(r.FullName) ? r.Username : r.FullName.Trim(),
                r.Rating,
                r.Comment,
                r.CreatedAt,
                r.UpdatedAt))
            .ToList();
    }

    public async Task<PlaceRatingSummary> GetSummaryAsync(
        int placeId,
        CancellationToken ct = default)
    {
        if (placeId <= 0)
        {
            return PlaceRatingSummary.Empty;
        }

        var stats = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => r.PlaceId == placeId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Average = g.Average(r => (double)r.Rating)
            })
            .FirstOrDefaultAsync(ct);

        if (stats is null || stats.Count == 0)
        {
            return PlaceRatingSummary.Empty;
        }

        return new PlaceRatingSummary(Math.Round(stats.Average, 1, MidpointRounding.AwayFromZero), stats.Count);
    }

    public async Task<IReadOnlyDictionary<int, PlaceRatingSummary>> GetSummariesForPlacesAsync(
        IEnumerable<int> placeIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(placeIds);

        var distinctIds = placeIds.Where(id => id > 0).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<int, PlaceRatingSummary>();
        }

        var grouped = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => distinctIds.Contains(r.PlaceId))
            .GroupBy(r => r.PlaceId)
            .Select(g => new
            {
                PlaceId = g.Key,
                Count = g.Count(),
                Average = g.Average(r => (double)r.Rating)
            })
            .ToListAsync(ct);

        return grouped.ToDictionary(
            x => x.PlaceId,
            x => new PlaceRatingSummary(Math.Round(x.Average, 1, MidpointRounding.AwayFromZero), x.Count));
    }

    public async Task<bool> DeleteOwnAsync(
        int placeId,
        int reviewId,
        int userId,
        CancellationToken ct = default)
    {
        if (placeId <= 0 || reviewId <= 0 || userId <= 0)
        {
            return false;
        }

        var review = await _dbContext.Reviews
            .FirstOrDefaultAsync(
                r => r.Id == reviewId && r.PlaceId == placeId && r.UserId == userId,
                ct);

        if (review is null)
        {
            return false;
        }

        var rating = review.Rating;

        _dbContext.Reviews.Remove(review);
        await _dbContext.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Deleted review {ReviewId} for PlaceId={PlaceId} by UserId={UserId} (previous Rating={Rating}).",
            reviewId,
            placeId,
            userId,
            rating);

        return true;
    }

    public async Task<Review?> GetOwnAsync(
        int placeId,
        int userId,
        CancellationToken ct = default)
    {
        if (placeId <= 0 || userId <= 0)
        {
            return null;
        }

        return await _dbContext.Reviews
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.PlaceId == placeId && r.UserId == userId, ct);
    }

    internal static bool IsUniqueReviewConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            return true;
        }

        // Hỗ trợ kiểm thử với SQLite hoặc inner exception mô phỏng vi phạm ràng buộc duy nhất UQ_Reviews_Place_User.
        var innerMessage = ex.InnerException?.Message ?? ex.Message;
        return innerMessage.Contains("UQ_Reviews_Place_User", StringComparison.OrdinalIgnoreCase)
            || innerMessage.Contains("UNIQUE constraint failed: Reviews.PlaceId, Reviews.UserId", StringComparison.OrdinalIgnoreCase);
    }
}
