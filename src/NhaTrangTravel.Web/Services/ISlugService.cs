namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ chuyển đổi tiêu đề tiếng Việt sang slug ASCII thân thiện URL và đảm bảo tính duy nhất.
/// Có thể tái sử dụng cho các tính năng quản trị (PR #13/#14).
/// </summary>
public interface ISlugService
{
    /// <summary>
    /// Chuyển chuỗi tiếng Việt có dấu sang slug viết thường không dấu phân tách bằng dấu gạch ngang.
    /// </summary>
    string Slugify(string input);

    /// <summary>
    /// Sinh slug duy nhất trên bảng <c>Places</c>; nếu trùng sẽ tự động gắn hậu tố <c>-2</c>, <c>-3</c>...
    /// </summary>
    Task<string> GenerateUniquePlaceSlugAsync(string title, CancellationToken ct = default);

    /// <summary>
    /// Sinh slug duy nhất trên bảng <c>Articles</c>; nếu trùng sẽ tự động gắn hậu tố <c>-2</c>, <c>-3</c>...
    /// </summary>
    Task<string> GenerateUniqueArticleSlugAsync(string title, CancellationToken ct = default);
}
