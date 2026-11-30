using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ quản lý bài viết cộng đồng trên bảng <c>Articles</c> (UC-13, UC-14).
/// </summary>
public interface IArticleService
{
    Task<int> SubmitAsync(ArticleFormModel model, string? userId, CancellationToken ct = default);

    Task<PagedResult<Article>> GetPublishedAsync(ArticleQuery query, CancellationToken ct = default);

    Task<Article?> GetPublishedBySlugAsync(string slug, CancellationToken ct = default);

    Task<PagedResult<Article>> GetPendingAsync(int page, int pageSize, CancellationToken ct = default);

    Task<PagedResult<Article>> GetForAdminAsync(string? status, int page, int pageSize, CancellationToken ct = default);

    Task<Article?> GetForModerationAsync(int id, CancellationToken ct = default);

    Task<bool> ApproveAsync(int id, string adminName, CancellationToken ct = default);

    Task<bool> RejectAsync(int id, string adminName, CancellationToken ct = default);

    Task<int> GetPendingCountAsync(CancellationToken ct = default);
}
