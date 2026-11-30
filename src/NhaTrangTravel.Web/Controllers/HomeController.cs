using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Articles;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    private const int HomeFeaturedLimit = 6;
    private const int HomeCommunityArticlesLimit = 6;

    private readonly IPlaceService _placeService;
    private readonly IArticleService _articleService;

    public HomeController(IPlaceService placeService, IArticleService articleService)
    {
        _placeService = placeService;
        _articleService = articleService;
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var featuredPlaces = await _placeService.GetFeaturedForHomeAsync(HomeFeaturedLimit, ct);
        var categories = await _placeService.GetCategoryOptionsAsync(ct);
        var regionCounts = await _placeService.GetRegionCountsAsync(ct);
        var publishedArticles = await _articleService.GetPublishedAsync(
            new ArticleQuery { Page = 1, PageSize = HomeCommunityArticlesLimit },
            ct);

        var nowUtc = DateTime.UtcNow;
        var viewModel = PlaceViewModelFactory.ToHomeViewModel(
            featuredPlaces,
            categories,
            regionCounts);

        viewModel.CommunityArticles = publishedArticles.Items
            .Select(a => ArticleCardViewModel.FromArticle(a, nowUtc))
            .ToList();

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
