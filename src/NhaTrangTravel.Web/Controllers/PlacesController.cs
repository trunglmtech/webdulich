using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
    private readonly IDonationService _donationService;
    private readonly ILogger<PlacesController> _logger;

    public PlacesController(
        IPlaceService placeService,
        IReviewService reviewService,
        IDonationService donationService,
        ILogger<PlacesController> logger)
    {
        _placeService = placeService ?? throw new ArgumentNullException(nameof(placeService));
        _reviewService = reviewService ?? throw new ArgumentNullException(nameof(reviewService));
        _donationService = donationService ?? throw new ArgumentNullException(nameof(donationService));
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

    [AllowAnonymous]
    [HttpGet("{id:int}/ung-ho")]
    public async Task<IActionResult> Donate(int id, CancellationToken ct = default)
    {
        var place = await GetDonatableTouristPlaceAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        var model = new DonateFormViewModel
        {
            AmountVnd = DonationTiers.All[1].AmountVnd
        };
        PopulateDonatePlaceContext(model, place);
        return View(model);
    }

    [AllowAnonymous]
    [HttpPost("{id:int}/ung-ho")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Donate)]
    public async Task<IActionResult> Donate(
        int id,
        [Bind(nameof(DonateFormViewModel.AmountVnd), nameof(DonateFormViewModel.DonorName))] DonateFormViewModel model,
        CancellationToken ct = default)
    {
        var place = await GetDonatableTouristPlaceAsync(id, ct);
        if (place is null)
        {
            return NotFound();
        }

        if (model.AmountVnd.HasValue && !DonationTiers.IsValidAmount(model.AmountVnd.Value))
        {
            ModelState.AddModelError(
                nameof(model.AmountVnd),
                "Mức tiền ủng hộ không hợp lệ. Vui lòng chọn một trong 4 mức 30.000đ, 50.000đ, 100.000đ hoặc 200.000đ.");
        }

        if (!ModelState.IsValid)
        {
            PopulateDonatePlaceContext(model, place);
            return View(model);
        }

        try
        {
            var created = await _donationService.CreatePendingRequestAsync(
                id,
                model.AmountVnd!.Value,
                model.DonorName,
                ct);

            return RedirectToAction(nameof(DonateGuide), new { id, @ref = created.ReferenceCode });
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(nameof(model.AmountVnd), ex.Message);
            PopulateDonatePlaceContext(model, place);
            return View(model);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [AllowAnonymous]
    [HttpGet("{id:int}/ung-ho/huong-dan")]
    public async Task<IActionResult> DonateGuide(
        int id,
        [FromQuery(Name = "ref")] string? referenceCode,
        CancellationToken ct = default)
    {
        var place = await GetDonatableTouristPlaceAsync(id, ct);
        if (place is null || string.IsNullOrWhiteSpace(referenceCode))
        {
            return NotFound();
        }

        var pendingRequest = await _donationService.GetPendingByReferenceAsync(id, referenceCode, ct);
        if (pendingRequest is null)
        {
            return NotFound();
        }

        return View(DonateGuideViewModel.FromRequest(pendingRequest));
    }

    private async Task<Place?> GetDonatableTouristPlaceAsync(int id, CancellationToken ct)
    {
        if (id <= 0)
        {
            return null;
        }

        var place = await _placeService.GetPublishedByIdAsync(id, ct);
        if (place is null)
        {
            return null;
        }

        if (!string.Equals(place.OwnerType, OwnerTypes.Tourist, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return place;
    }

    private static void PopulateDonatePlaceContext(DonateFormViewModel model, Place place)
    {
        var nowUtc = DateTime.UtcNow;
        var isHot = PlaceViewModelFactory.IsBoostActive(place.BoostUntil, nowUtc);
        var regionLabel = RegionLabels.GetLabel(place.Region);

        model.PlaceId = place.Id;
        model.PlaceName = place.Name;
        model.PlaceSlug = place.Slug;
        model.RegionLabel = string.IsNullOrEmpty(regionLabel)
            ? RegionLabels.GetLabel(RegionType.NhaTrang)
            : regionLabel;
        model.CategoryName = place.Category?.Name ?? string.Empty;
        model.AuthorName = place.AuthorName;
        model.DonationTotal = place.DonationTotal;
        model.IsHot = isHot;
        model.BoostUntilVietnamText = isHot && place.BoostUntil.HasValue
            ? DonateGuideViewModel.FormatVietnamDate(place.BoostUntil.Value)
            : null;
        model.Tiers = DonationTiers.All;
    }
}
