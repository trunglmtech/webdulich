using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ tiếp nhận bài review địa điểm do khách du lịch gửi (luôn tạo ở trạng thái chờ duyệt theo INV-4).
/// </summary>
public interface ITouristPostService
{
    Task<int> SubmitAsync(SubmitReviewViewModel model, string? userId, CancellationToken ct = default);
}
