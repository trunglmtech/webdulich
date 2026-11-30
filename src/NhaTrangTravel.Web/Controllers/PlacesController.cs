using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Controllers;

[AllowAnonymous]
[Route("dia-diem")]
public class PlacesController : Controller
{
    private const int RelatedLimit = 3;

    private readonly IPlaceService _placeService;
    private readonly IReviewService _reviewService;
    private readonly ILogger<PlacesController> _logger;

    public PlacesController(
        IPlaceService placeService,
        IReviewService reviewService,
        ILogger<PlacesController> logger)
    {
        _placeService = placeService ?? throw new ArgumentNullException(nameof(placeService));
        _reviewService = reviewService ?? throw new ArgumentNullException(nameof(reviewService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
        var categories = await _placeService.GetCategoryOptionsAsync(ct);
        var ratingSummaries = await _reviewService.GetSummariesForPlacesAsync(
            paged.Items.Select(p => p.Id),
            ct);

        var viewModel = PlaceViewModelFactory.ToListViewModel(
            paged,
            keyword,
            categoryId,
            region,
            categories,
            ratingSummaries: ratingSummaries);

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
        var reviews = await _reviewService.GetForPlaceAsync(id, ct);
        var ratingSummary = await _reviewService.GetSummaryAsync(id, ct);
        var relatedRatingSummaries = await _reviewService.GetSummariesForPlacesAsync(
            related.Select(p => p.Id),
            ct);

        Review? myReview = null;
        var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(rawUserId, out var currentUserId) && currentUserId > 0)
        {
            myReview = await _reviewService.GetOwnAsync(id, currentUserId, ct);
        }

        var viewModel = PlaceViewModelFactory.ToDetailViewModel(
            place,
            related,
            viewCountOverride: incremented ? place.ViewCount + 1 : place.ViewCount,
            reviews: reviews,
            ratingSummary: ratingSummary,
            myReview: myReview,
            relatedRatingSummaries: relatedRatingSummaries);

        return View(viewModel);
    }
}
