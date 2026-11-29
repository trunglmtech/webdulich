using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Controllers;

[AllowAnonymous]
[Route("dia-diem")]
public class PlacesController : Controller
{
    private const int RelatedLimit = 3;

    private readonly IPlaceService _placeService;
    private readonly ApplicationDbContext _db;

    public PlacesController(IPlaceService placeService, ApplicationDbContext db)
    {
        _placeService = placeService;
        _db = db;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? keyword,
        int? categoryId,
        string? region,
        int page = 1,
        CancellationToken ct = default)
    {
        var query = new PlaceQuery
        {
            Keyword = keyword,
            CategoryId = categoryId,
            Region = region,
            Page = page,
            PageSize = PlaceQuery.DefaultPageSize
        };

        var paged = await _placeService.GetPagedAsync(query, ct);
        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

        var viewModel = PlaceViewModelFactory.ToListViewModel(
            paged,
            keyword,
            categoryId,
            region,
            categories);

        return View(viewModel);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var place = await _placeService.GetPublishedByIdAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        var incremented = await _placeService.IncrementViewCountAsync(id, ct);
        var related = await _placeService.GetRelatedAsync(id, RelatedLimit, ct);

        var viewModel = PlaceViewModelFactory.ToDetailViewModel(
            place,
            related,
            viewCountOverride: incremented ? place.ViewCount + 1 : place.ViewCount);

        return View(viewModel);
    }
}
