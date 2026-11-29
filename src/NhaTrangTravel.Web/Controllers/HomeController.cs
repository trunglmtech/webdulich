using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    private const int HomeFeaturedLimit = 6;

    private readonly IPlaceService _placeService;
    private readonly ApplicationDbContext _db;

    public HomeController(IPlaceService placeService, ApplicationDbContext db)
    {
        _placeService = placeService;
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var featuredPlaces = await _placeService.GetFeaturedForHomeAsync(HomeFeaturedLimit, ct);

        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

        var regionCountsList = await _db.Places
            .AsNoTracking()
            .Where(p => p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved)
            .GroupBy(p => p.Region)
            .Select(g => new { Region = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var regionCounts = regionCountsList
            .ToDictionary(x => x.Region, x => x.Count, StringComparer.OrdinalIgnoreCase);

        var totalPublished = regionCountsList.Sum(x => x.Count);

        var viewModel = PlaceViewModelFactory.ToHomeViewModel(
            featuredPlaces,
            categories,
            regionCounts,
            totalPublished);

        return View(viewModel);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        ViewData["StatusCode"] = 500;
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View();
    }

    [Route("/Home/StatusCode/{statusCode:int}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HandleStatusCode(int statusCode)
    {
        ViewData["StatusCode"] = statusCode;
        ViewData["RequestId"] = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        return View("Error");
    }
}
