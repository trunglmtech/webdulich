using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ xử lý ủng hộ (donate) mô phỏng để đẩy bài review du khách lên trang đầu (UC-15, UC-16).
/// Danh sách yêu cầu chờ lưu tạm trong <c>IMemoryCache</c> (TTL 24 giờ); không tạo bảng CSDL mới.
/// </summary>
public interface IDonationService
{
    /// <summary>
    /// Tạo yêu cầu ủng hộ chờ Admin xác nhận.
    /// Chỉ cho phép bài viết <c>OwnerType = tourist</c>, <c>ApprovalStatus = approved</c>, <c>IsPublished = true</c>
    /// và mức tiền thuộc 4 mức quy định trong <see cref="DonationTiers"/>.
    /// </summary>
    Task<DonationRequest> CreatePendingRequestAsync(
        int placeId,
        int amountVnd,
        string? donorName,
        CancellationToken ct = default);

    /// <summary>
    /// Lấy danh sách các yêu cầu ủng hộ còn hạn (trong vòng 24 giờ) đang chờ Admin xác nhận.
    /// </summary>
    Task<IReadOnlyList<DonationRequest>> GetPendingAsync(CancellationToken ct = default);

    /// <summary>
    /// Tra cứu yêu cầu chờ theo <paramref name="placeId"/> và <paramref name="referenceCode"/>
    /// để hiển thị trang hướng dẫn chuyển khoản mô phỏng.
    /// </summary>
    Task<DonationRequest?> GetPendingByReferenceAsync(
        int placeId,
        string referenceCode,
        CancellationToken ct = default);

    /// <summary>
    /// Đếm nhanh số yêu cầu ủng hộ đang chờ xác nhận (phục vụ badge menu quản trị).
    /// </summary>
    Task<int> GetPendingCountAsync(CancellationToken ct = default);

    /// <summary>
    /// Xác nhận nguyên tử một yêu cầu ủng hộ: xóa khỏi cache trước dưới khóa (chống race condition / bấm đúp),
    /// sau đó cộng <c>DonationTotal</c> và gia hạn <c>BoostUntil</c> bằng một câu <c>UPDATE</c> nguyên tử.
    /// Trả về <c>false</c> nếu yêu cầu không tồn tại, đã được xử lý, đã hết hạn hoặc bài viết không còn tồn tại.
    /// </summary>
    Task<bool> ConfirmAsync(Guid requestId, string adminName, CancellationToken ct = default);

    /// <summary>
    /// Từ chối / hủy yêu cầu ủng hộ chờ xác nhận khỏi cache mà KHÔNG thay đổi <c>DonationTotal</c> hay <c>BoostUntil</c>.
    /// </summary>
    Task<bool> DismissAsync(Guid requestId, string adminName, CancellationToken ct = default);
}
