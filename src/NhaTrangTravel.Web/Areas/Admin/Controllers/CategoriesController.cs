using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.Areas.Admin.Controllers;

/// <summary>
/// Quản trị danh mục địa điểm (CRUD) — chỉ dành cho quản trị viên (<see cref="AdminBaseController"/>).
/// </summary>
public class CategoriesController : AdminBaseController
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var items = await _categoryService.GetAllWithPlaceCountAsync(ct);
        return View(items);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CategoryFormModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryFormModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            await _categoryService.CreateAsync(model, ct);
            TempData["CategorySuccess"] = $"Đã thêm danh mục \"{model.Name.Trim()}\" thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (DuplicateCategoryException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var category = await _categoryService.GetByIdAsync(id, ct);
        if (category is null)
        {
            return NotFound();
        }

        ViewData["CategoryId"] = category.Id;
        ViewData["CurrentSlug"] = category.Slug;

        var model = new CategoryFormModel
        {
            Name = category.Name,
            Description = category.Description,
            DisplayOrder = category.DisplayOrder
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryFormModel model, CancellationToken ct = default)
    {
        var existing = await _categoryService.GetByIdAsync(id, ct);
        if (existing is null)
        {
            return NotFound();
        }

        ViewData["CategoryId"] = id;
        ViewData["CurrentSlug"] = existing.Slug;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var updated = await _categoryService.UpdateAsync(id, model, ct);
            if (!updated)
            {
                return NotFound();
            }

            TempData["CategorySuccess"] = $"Đã cập nhật danh mục \"{model.Name.Trim()}\" thành công.";
            return RedirectToAction(nameof(Index));
        }
        catch (DuplicateCategoryException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var items = await _categoryService.GetAllWithPlaceCountAsync(ct);
        var category = items.FirstOrDefault(c => c.Id == id);
        if (category is null)
        {
            return NotFound();
        }

        return View(category);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct = default)
    {
        var result = await _categoryService.DeleteAsync(id, ct);

        if (result.Status == CategoryDeleteStatus.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData["CategoryWarning"] = result.Reason;
            return RedirectToAction(nameof(Index));
        }

        TempData["CategorySuccess"] = result.Reason;
        return RedirectToAction(nameof(Index));
    }
}
