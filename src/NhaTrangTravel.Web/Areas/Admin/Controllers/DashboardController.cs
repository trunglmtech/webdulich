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

    public DashboardController(ITouristPostService touristPostService)
    {
        _touristPostService = touristPostService ?? throw new ArgumentNullException(nameof(touristPostService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var pendingCount = await _touristPostService.GetPendingCountAsync(ct);
        ViewData["PendingModerationCount"] = pendingCount;

        return View(new AdminDashboardViewModel
        {
            PendingModerationCount = pendingCount
        });
    }
}
