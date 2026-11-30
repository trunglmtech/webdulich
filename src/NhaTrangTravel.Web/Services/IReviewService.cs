using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Trạng thái kết quả khi người dùng gửi hoặc cập nhật đánh giá địa điểm.
/// </summary>
public enum ReviewSubmitStatus
{
    Created,
    Updated,
    PlaceNotFound,
    InvalidRating,
    CommentTooLong
}

/// <summary>
/// Kết quả thao tác tạo mới hoặc cập nhật đánh giá.
/// </summary>
public sealed record ReviewSubmitResult(
    ReviewSubmitStatus Status,
    Review? Review = null,
    string? ErrorMessage = null)
{
    public bool Succeeded => Status is ReviewSubmitStatus.Created or ReviewSubmitStatus.Updated;
}

/// <summary>
/// Thông tin tổng hợp điểm đánh giá của một địa điểm.
/// </summary>
public sealed record PlaceRatingSummary(double? Average, int Count)
{
    public static readonly PlaceRatingSummary Empty = new(null, 0);
}

/// <summary>
/// Dữ liệu hiển thị một đánh giá công khai của du khách (không bao gồm email).
/// </summary>
public sealed record PlaceReviewItem(
    int Id,
    int PlaceId,
    int UserId,
    string ReviewerDisplayName,
    int Rating,
    string? Comment,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>
/// Dịch vụ quản lý đánh giá địa điểm du lịch (Reviews).
/// Mỗi người dùng đã đăng nhập chỉ có tối đa 1 đánh giá cho mỗi địa điểm; gửi lần 2 sẽ cập nhật bản ghi cũ.
/// </summary>
public interface IReviewService
{
    Task<ReviewSubmitResult> CreateOrUpdateAsync(
        int placeId,
        int userId,
        int rating,
        string? comment,
        CancellationToken ct = default);

    Task<IReadOnlyList<PlaceReviewItem>> GetForPlaceAsync(
        int placeId,
        CancellationToken ct = default);

    Task<PlaceRatingSummary> GetSummaryAsync(
        int placeId,
        CancellationToken ct = default);

    /// <summary>
    /// Lấy điểm trung bình và số lượt đánh giá cho nhiều địa điểm trong một truy vấn gộp (GroupBy) để tránh N+1.
    /// </summary>
    Task<IReadOnlyDictionary<int, PlaceRatingSummary>> GetSummariesForPlacesAsync(
        IEnumerable<int> placeIds,
        CancellationToken ct = default);

    Task<bool> DeleteOwnAsync(
        int placeId,
        int reviewId,
        int userId,
        CancellationToken ct = default);

    Task<Review?> GetOwnAsync(
        int placeId,
        int userId,
        CancellationToken ct = default);
}
