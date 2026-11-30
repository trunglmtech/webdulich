using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị xác nhận hoặc từ chối yêu cầu ủng hộ (donate) đẩy bài review lên đầu trang (UC-16).
/// Kế thừa <see cref="AdminBaseController"/> (<c>[Area("Admin")]</c>, <c>[Authorize(Roles = "Admin")]</c>).
/// </summary>
public sealed class DonationController : AdminBaseController
{
    private readonly IDonationService _donationService;

    public DonationController(IDonationService donationService)
    {
        _donationService = donationService ?? throw new ArgumentNullException(nameof(donationService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var pending = await _donationService.GetPendingAsync(ct);
        ViewData["PendingDonationCount"] = pending.Count;

        var viewModel = new AdminDonationListViewModel
        {
            Items = pending.Select(AdminDonationItemViewModel.FromRequest).ToList()
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct = default)
    {
        var adminName = User.Identity?.Name ?? "admin";
        var confirmed = id != Guid.Empty && await _donationService.ConfirmAsync(id, adminName, ct);

        if (confirmed)
        {
            TempData["DonationSuccess"] =
                "Đã xác nhận yêu cầu ủng hộ. Tổng tiền ủng hộ đã được cộng dồn và bài viết đã được đẩy lên vị trí HOT.";
        }
        else
        {
            TempData["DonationWarning"] =
                "Không thể xác nhận yêu cầu này. Yêu cầu có thể đã được xử lý bởi quản trị viên khác, đã hết hạn 24 giờ hoặc bài viết không còn tồn tại.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct = default)
    {
        var adminName = User.Identity?.Name ?? "admin";
        var dismissed = id != Guid.Empty && await _donationService.DismissAsync(id, adminName, ct);

        if (dismissed)
        {
            TempData["DonationSuccess"] =
                "Đã từ chối và xóa yêu cầu ủng hộ khỏi hàng đợi. Tổng tiền ủng hộ của bài viết không thay đổi.";
        }
        else
        {
            TempData["DonationWarning"] =
                "Không tìm thấy yêu cầu ủng hộ trong hàng đợi hoặc yêu cầu đã được xử lý trước đó.";
        }

        return RedirectToAction(nameof(Index));
    }
}
