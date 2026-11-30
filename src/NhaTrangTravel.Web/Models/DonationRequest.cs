namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Yêu cầu ủng hộ bài viết cộng đồng đang chờ Admin xác nhận, lưu tạm trong <c>IMemoryCache</c> (TTL 24 giờ).
/// Không tạo bảng giao dịch mới; chỉ lưu tổng tích lũy <c>Articles.DonationTotal</c> và hạn <c>Articles.BoostUntil</c>.
/// </summary>
public sealed class DonationRequest
{
    public Guid Id { get; init; }

    public int ArticleId { get; init; }

    public string ArticleTitle { get; init; } = string.Empty;

    public string ArticleSlug { get; init; } = string.Empty;

    public int AmountVnd { get; init; }

    public int Days { get; init; }

    public string? DonorName { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    /// <summary>
    /// Mã tham chiếu ngắn từ <see cref="Id"/> để du khách ghi vào nội dung chuyển khoản mô phỏng.
    /// </summary>
    public string ReferenceCode { get; init; } = string.Empty;
}
