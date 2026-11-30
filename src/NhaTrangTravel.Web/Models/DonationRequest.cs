namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Yêu cầu ủng hộ đang chờ Admin xác nhận, lưu tạm trong <c>IMemoryCache</c> (TTL 24 giờ).
/// Không tạo bảng CSDL mới để bảo toàn thiết kế đúng 3 bảng (<c>Users</c>, <c>Categories</c>, <c>Places</c>).
/// </summary>
public sealed class DonationRequest
{
    public Guid Id { get; init; }

    public int PlaceId { get; init; }

    public string PlaceName { get; init; } = string.Empty;

    public string PlaceSlug { get; init; } = string.Empty;

    public int AmountVnd { get; init; }

    public int Days { get; init; }

    public string? DonorName { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    /// <summary>
    /// Mã tham chiếu ngắn từ <see cref="Id"/> để du khách ghi vào nội dung chuyển khoản mô phỏng.
    /// </summary>
    public string ReferenceCode { get; init; } = string.Empty;
}
