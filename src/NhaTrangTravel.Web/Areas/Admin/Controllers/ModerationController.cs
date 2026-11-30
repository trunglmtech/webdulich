using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị duyệt / từ chối bài đánh giá do du khách gửi (UC-14).
/// Kế thừa <see cref="AdminBaseController"/> (<c>[Area("Admin")]</c>, <c>[Authorize(Roles = "Admin")]</c>).
/// Mọi thao tác thay đổi dữ liệu bắt buộc dùng HTTP POST kèm Anti-Forgery Token.
/// </summary>
public sealed class ModerationController : AdminBaseController
{
    public const int DefaultPageSize = 10;

    private readonly ITouristPostService _touristPostService;

    public ModerationController(ITouristPostService touristPostService)
    {
        _touristPostService = touristPostService ?? throw new ArgumentNullException(nameof(touristPostService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(page, 1);
        var paged = await _touristPostService.GetPendingAsync(normalizedPage, DefaultPageSize, ct);

        if (paged.TotalPages > 0 && normalizedPage > paged.TotalPages)
        {
            normalizedPage = paged.TotalPages;
            paged = await _touristPostService.GetPendingAsync(normalizedPage, DefaultPageSize, ct);
        }

        ViewData["PendingModerationCount"] = paged.TotalCount;

        var viewModel = new ModerationListViewModel
        {
            Items = paged.Items.Select(ModerationListItemViewModel.FromPlace).ToList(),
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

        var place = await _touristPostService.GetForModerationAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        return View(ModerationDetailViewModel.FromPlace(place));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct = default)
    {
        var succeeded = id > 0 && await _touristPostService.ApproveAsync(id, ct);
        if (succeeded)
        {
            TempData["ModerationSuccess"] = "Đã duyệt bài đánh giá. Bài viết hiện đã hiển thị công khai.";
        }
        else
        {
            TempData["ModerationWarning"] = "Không tìm thấy bài đánh giá của khách hoặc bài viết đã bị xóa trước đó.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct = default)
    {
        var succeeded = id > 0 && await _touristPostService.RejectAsync(id, ct);
        if (succeeded)
        {
            TempData["ModerationSuccess"] = "Đã từ chối bài đánh giá. Bài viết sẽ không hiển thị công khai.";
        }
        else
        {
            TempData["ModerationWarning"] = "Không tìm thấy bài đánh giá của khách hoặc bài viết đã bị xóa trước đó.";
        }

        return RedirectToAction(nameof(Index));
    }
}
