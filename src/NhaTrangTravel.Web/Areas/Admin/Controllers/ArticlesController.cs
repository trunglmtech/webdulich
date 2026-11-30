using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị duyệt / từ chối bài viết cộng đồng trên bảng <c>Articles</c> (UC-14).
/// Kế thừa <see cref="AdminBaseController"/> (<c>[Area("Admin")]</c>, <c>[Authorize(Roles = "Admin")]</c>).
/// </summary>
public sealed class ArticlesController : AdminBaseController
{
    public const int DefaultPageSize = 10;

    private readonly IArticleService _articleService;

    public ArticlesController(IArticleService articleService)
    {
        _articleService = articleService ?? throw new ArgumentNullException(nameof(articleService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? status = ArticleStatuses.Pending, int page = 1, CancellationToken ct = default)
    {
        var normalizedStatus = NormalizeStatusFilter(status);
        var normalizedPage = Math.Max(page, 1);

        var paged = await _articleService.GetForAdminAsync(normalizedStatus, normalizedPage, DefaultPageSize, ct);
        if (paged.TotalPages > 0 && normalizedPage > paged.TotalPages)
        {
            normalizedPage = paged.TotalPages;
            paged = await _articleService.GetForAdminAsync(normalizedStatus, normalizedPage, DefaultPageSize, ct);
        }

        var pendingCount = await _articleService.GetPendingCountAsync(ct);
        ViewData["PendingModerationCount"] = pendingCount;

        var viewModel = new AdminArticleListViewModel
        {
            Items = paged.Items.Select(AdminArticleListItemViewModel.FromArticle).ToList(),
            StatusFilter = normalizedStatus,
            PendingCount = pendingCount,
            TotalCount = paged.TotalCount,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalPages = paged.TotalPages
        };

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        var article = await _articleService.GetForModerationAsync(id, ct);
        if (article is null)
        {
            return NotFound();
        }

        ViewData["PendingModerationCount"] = await _articleService.GetPendingCountAsync(ct);
        return View(AdminArticleDetailViewModel.FromArticle(article));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct = default)
    {
        var adminName = User.Identity?.Name ?? "admin";
        var succeeded = id > 0 && await _articleService.ApproveAsync(id, adminName, ct);
        if (succeeded)
        {
            TempData["ArticleModerationSuccess"] = "Đã duyệt bài viết. Bài viết hiện đã hiển thị công khai.";
        }
        else
        {
            TempData["ArticleModerationWarning"] = "Không tìm thấy bài viết hoặc bài viết đã bị xóa trước đó.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct = default)
    {
        var adminName = User.Identity?.Name ?? "admin";
        var succeeded = id > 0 && await _articleService.RejectAsync(id, adminName, ct);
        if (succeeded)
        {
            TempData["ArticleModerationSuccess"] = "Đã từ chối bài viết. Bài viết sẽ không hiển thị công khai.";
        }
        else
        {
            TempData["ArticleModerationWarning"] = "Không tìm thấy bài viết hoặc bài viết đã bị xóa trước đó.";
        }

        return RedirectToAction(nameof(Index));
    }

    private static string NormalizeStatusFilter(string? status)
    {
        var normalized = status?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return ArticleStatuses.Pending;
        }

        if (string.Equals(normalized, "all", StringComparison.Ordinal)
            || ArticleStatuses.All.Contains(normalized, StringComparer.Ordinal))
        {
            return normalized;
        }

        return ArticleStatuses.Pending;
    }
}
