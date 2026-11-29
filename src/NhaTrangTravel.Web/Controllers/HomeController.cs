using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    private const int HomeFeaturedLimit = 6;

    private readonly IPlaceService _placeService;

    public HomeController(IPlaceService placeService)
    {
        _placeService = placeService;
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var featuredPlaces = await _placeService.GetFeaturedForHomeAsync(HomeFeaturedLimit, ct);
        var categories = await _placeService.GetCategoryOptionsAsync(ct);
        var regionCounts = await _placeService.GetRegionCountsAsync(ct);

        var viewModel = PlaceViewModelFactory.ToHomeViewModel(
            featuredPlaces,
            categories,
            regionCounts);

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
