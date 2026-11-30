using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Admin;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị địa điểm du lịch (CRUD kèm upload ảnh) — chỉ dành cho quản trị viên (<see cref="AdminBaseController"/>).
/// </summary>
public class PlacesController : AdminBaseController
{
    private readonly IAdminPlaceService _adminPlaceService;
    private readonly IPlaceService _placeService;

    public PlacesController(
        IAdminPlaceService adminPlaceService,
        IPlaceService placeService)
    {
        _adminPlaceService = adminPlaceService ?? throw new ArgumentNullException(nameof(adminPlaceService));
        _placeService = placeService ?? throw new ArgumentNullException(nameof(placeService));
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AdminPlaceQuery query, CancellationToken ct = default)
    {
        query ??= new AdminPlaceQuery();
        var paged = await _adminPlaceService.GetPagedAsync(query, ct);
        var categories = await _placeService.GetCategoryOptionsAsync(includeEmpty: true, ct);

        var vm = new AdminPlaceIndexViewModel
        {
            Places = paged,
            Query = query,
            Categories = categories,
            Regions = BuildRegionOptions(),
            NowUtc = DateTime.UtcNow
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct = default)
    {
        await PopulateFormOptionsAsync(ct);
        return View(new AdminPlaceFormModel
        {
            Region = RegionLabels.NhaTrangKey,
            IsPublished = true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminPlaceFormModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync(ct);
            return View(model);
        }

        try
        {
            var adminName = User.Identity?.Name ?? "admin";
            await _adminPlaceService.CreateAsync(model, adminName, ct);
            TempData["PlaceSuccess"] = $"Đã thêm địa điểm \"{model.Name.Trim()}\" thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (AdminPlaceValidationException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            await PopulateFormOptionsAsync(ct);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var place = await _adminPlaceService.GetByIdAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        await PopulateFormOptionsAsync(ct);
        ViewData["PlaceId"] = place.Id;
        ViewData["CurrentSlug"] = place.Slug;
        ViewData["IsUnapprovedTouristPost"] =
            string.Equals(place.OwnerType, OwnerTypes.Tourist, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(place.ApprovalStatus, ApprovalStatuses.Approved, StringComparison.OrdinalIgnoreCase);

        var model = new AdminPlaceFormModel
        {
            Name = place.Name,
            CategoryId = place.CategoryId,
            Region = place.Region,
            Summary = place.Summary,
            Description = place.Description,
            Address = place.Address,
            OpeningHours = place.OpeningHours,
            TicketPrice = place.TicketPrice,
            IsFeatured = place.IsFeatured,
            IsPublished = place.IsPublished,
            CurrentImageUrl = place.ImageUrl
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminPlaceFormModel model, CancellationToken ct = default)
    {
        var existing = await _adminPlaceService.GetByIdAsync(id, ct);
        if (existing is null)
        {
            return NotFound();
        }

        ViewData["PlaceId"] = id;
        ViewData["CurrentSlug"] = existing.Slug;
        ViewData["IsUnapprovedTouristPost"] =
            string.Equals(existing.OwnerType, OwnerTypes.Tourist, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(existing.ApprovalStatus, ApprovalStatuses.Approved, StringComparison.OrdinalIgnoreCase);
        model.CurrentImageUrl = existing.ImageUrl;

        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync(ct);
            return View(model);
        }

        try
        {
            var adminName = User.Identity?.Name ?? "admin";
            var updated = await _adminPlaceService.UpdateAsync(id, model, adminName, ct);
            if (!updated)
            {
                return NotFound();
            }

            TempData["PlaceSuccess"] = $"Đã cập nhật địa điểm \"{model.Name.Trim()}\" thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (AdminPlaceValidationException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            await PopulateFormOptionsAsync(ct);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var place = await _adminPlaceService.GetByIdAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        return View(place);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct = default)
    {
        var place = await _adminPlaceService.GetByIdAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        var adminName = User.Identity?.Name ?? "admin";
        var deleted = await _adminPlaceService.DeleteAsync(id, adminName, ct);
        if (!deleted)
        {
            return NotFound();
        }

        TempData["PlaceSuccess"] = $"Đã xóa địa điểm \"{place.Name}\" thành công.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateFormOptionsAsync(CancellationToken ct)
    {
        ViewData["Categories"] = await _placeService.GetCategoryOptionsAsync(includeEmpty: true, ct);
        ViewData["Regions"] = BuildRegionOptions();
    }

    private static IReadOnlyList<RegionOption> BuildRegionOptions()
    {
        return Enum.GetValues<RegionType>()
            .Select(r => new RegionOption(RegionLabels.ToKey(r), RegionLabels.GetLabel(r)))
            .ToList();
    }
}
