using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Admin dashboard entry point. Inherits <see cref="AdminBaseController"/> ([Authorize(Roles = "Admin")]).
/// </summary>
public class DashboardController : AdminBaseController
{
    private readonly IArticleService _articleService;
    private readonly IAdminPlaceService _adminPlaceService;
    private readonly ICategoryService _categoryService;

    public DashboardController(
        IArticleService articleService,
        IAdminPlaceService adminPlaceService,
        ICategoryService categoryService)
    {
        _articleService = articleService ?? throw new ArgumentNullException(nameof(articleService));
        _adminPlaceService = adminPlaceService ?? throw new ArgumentNullException(nameof(adminPlaceService));
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var pendingCount = await _articleService.GetPendingCountAsync(ct);
        var totalPlaceCount = await _adminPlaceService.GetTotalCountAsync(ct);
        var categoryCount = await _categoryService.GetCountAsync(ct);
        ViewData["PendingModerationCount"] = pendingCount;

        return View(new AdminDashboardViewModel
        {
            PendingModerationCount = pendingCount,
            TotalPlaceCount = totalPlaceCount,
            CategoryCount = categoryCount
        });
    }
}
