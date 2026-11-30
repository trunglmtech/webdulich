using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Admin dashboard entry point. Inherits <see cref="AdminBaseController"/> ([Authorize(Roles = "Admin")]).
/// </summary>
public class DashboardController : AdminBaseController
{
    private readonly ITouristPostService _touristPostService;
    private readonly ICategoryService _categoryService;

    public DashboardController(
        ITouristPostService touristPostService,
        ICategoryService categoryService)
    {
        _touristPostService = touristPostService ?? throw new ArgumentNullException(nameof(touristPostService));
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var pendingCount = await _touristPostService.GetPendingCountAsync(ct);
        var categoryCount = await _categoryService.GetCountAsync(ct);
        ViewData["PendingModerationCount"] = pendingCount;

        return View(new AdminDashboardViewModel
        {
            PendingModerationCount = pendingCount,
            CategoryCount = categoryCount
        });
    }
}
