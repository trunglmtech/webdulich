namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Tham số truy vấn danh sách địa điểm công khai (tìm kiếm, lọc danh mục, lọc khu vực và phân trang).
/// </summary>
public sealed class PlaceQuery
{
    public const int DefaultPageSize = 9;
    public const int MaxPageSize = 48;

    public string? Keyword { get; init; }

    public int? CategoryId { get; init; }

    /// <summary>
    /// Khóa khu vực ASCII (<c>nha-trang</c>, <c>bac-nha-trang</c>, <c>nam-nha-trang</c>, <c>tay-nha-trang</c>).
    /// Nếu null, rỗng hoặc không hợp lệ thì bộ lọc khu vực sẽ bị bỏ qua (trả tất cả khu vực).
    /// </summary>
    public string? Region { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;
}
