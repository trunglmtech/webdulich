namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Tham số truy vấn danh sách bài viết cộng đồng đã duyệt (tìm kiếm, lọc danh mục, khu vực và phân trang).
/// </summary>
public sealed class ArticleQuery
{
    public const int DefaultPageSize = 9;
    public const int MaxPageSize = 48;

    public string? Keyword { get; init; }

    public int? CategoryId { get; init; }

    public string? Region { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;
}
