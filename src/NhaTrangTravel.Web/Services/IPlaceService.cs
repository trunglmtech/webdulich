using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ truy vấn địa điểm du lịch công khai (tuân thủ INV-3: luôn lọc <c>IsPublished == true</c> và <c>ApprovalStatus == "approved"</c>).
/// </summary>
public interface IPlaceService
{
    /// <summary>
    /// Lấy danh sách địa điểm công khai có phân trang, tìm kiếm, lọc danh mục và khu vực,
    /// sắp xếp ưu tiên bài đang HOT (<c>BoostUntil &gt; nowUtc</c>), nổi bật, mới nhất.
    /// Nếu <see cref="PlaceQuery.Region"/> không hợp lệ thì bỏ qua bộ lọc khu vực và trả về tất cả khu vực.
    /// </summary>
    Task<PagedResult<Place>> GetPagedAsync(PlaceQuery query, CancellationToken ct = default);

    /// <summary>
    /// Lấy chi tiết một địa điểm công khai theo <paramref name="id"/> (không tự tăng <c>ViewCount</c>).
    /// Trả về <c>null</c> nếu không tồn tại hoặc chưa xuất bản/chưa được duyệt.
    /// </summary>
    Task<Place?> GetPublishedByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Lấy danh sách địa điểm nổi bật cho Trang chủ, bao gồm cả bài đang được đẩy HOT (<c>BoostUntil &gt; nowUtc</c>)
    /// lẫn bài đánh dấu nổi bật (<c>IsFeatured</c>), sắp xếp theo thứ tự ưu tiên HOT trước.
    /// </summary>
    Task<IReadOnlyList<Place>> GetFeaturedForHomeAsync(int limit, CancellationToken ct = default);

    /// <summary>
    /// Lấy tối đa <paramref name="limit"/> địa điểm công khai liên quan cùng danh mục và khác <paramref name="placeId"/>.
    /// </summary>
    Task<IReadOnlyList<Place>> GetRelatedAsync(int placeId, int limit, CancellationToken ct = default);

    /// <summary>
    /// Tăng <c>ViewCount</c> thêm 1 cho địa điểm công khai (<c>IsPublished == true</c> và <c>ApprovalStatus == "approved"</c>).
    /// Trả về <c>true</c> nếu địa điểm tồn tại và được cập nhật; ngược lại trả về <c>false</c>.
    /// </summary>
    Task<bool> IncrementViewCountAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Lấy danh sách danh mục có ít nhất một địa điểm công khai (<c>IsPublished == true</c> và <c>ApprovalStatus == "approved"</c>),
    /// sắp xếp theo <c>DisplayOrder</c> rồi <c>Name</c>.
    /// </summary>
    Task<IReadOnlyList<CategoryOption>> GetCategoryOptionsAsync(CancellationToken ct = default);

    /// <summary>
    /// Lấy danh sách danh mục sắp xếp theo <c>DisplayOrder</c> rồi <c>Name</c>.
    /// Khi <paramref name="includeEmpty"/> là <c>true</c>, trả về toàn bộ danh mục kể cả danh mục chưa có bài viết công khai (phục vụ form gửi bài).
    /// </summary>
    Task<IReadOnlyList<CategoryOption>> GetCategoryOptionsAsync(bool includeEmpty, CancellationToken ct = default);

    /// <summary>
    /// Đếm số lượng địa điểm công khai (<c>IsPublished == true</c> và <c>ApprovalStatus == "approved"</c>) theo đủ 4 khu vực.
    /// Khu vực chưa có địa điểm công khai trả về 0.
    /// </summary>
    Task<IReadOnlyDictionary<RegionType, int>> GetRegionCountsAsync(CancellationToken ct = default);
}
