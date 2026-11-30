using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ tiếp nhận và kiểm duyệt bài review địa điểm do khách du lịch gửi
/// (tạo ở trạng thái chờ duyệt theo INV-4; duyệt/từ chối giữ nguyên bất biến INV-3, INV-5).
/// </summary>
public interface ITouristPostService
{
    Task<int> SubmitAsync(SubmitReviewViewModel model, string? userId, CancellationToken ct = default);

    Task<PagedResult<Place>> GetPendingAsync(int page, int pageSize, CancellationToken ct = default);

    Task<int> GetPendingCountAsync(CancellationToken ct = default);

    Task<Place?> GetForModerationAsync(int id, CancellationToken ct = default);

    Task<bool> ApproveAsync(int id, CancellationToken ct = default);

    Task<bool> RejectAsync(int id, CancellationToken ct = default);
}
