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
    private const string SubmittedReviewTitleKey = "SubmittedReviewTitle";

    private readonly IPlaceService _placeService;
    private readonly ITouristPostService _touristPostService;
    private readonly IDonationService _donationService;
    private readonly ILogger<PlacesController> _logger;

    public PlacesController(
        IPlaceService placeService,
        ITouristPostService touristPostService,
        IDonationService donationService,
        ILogger<PlacesController> logger)
    {
        _placeService = placeService ?? throw new ArgumentNullException(nameof(placeService));
        _touristPostService = touristPostService ?? throw new ArgumentNullException(nameof(touristPostService));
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

    [AllowAnonymous]
    [HttpGet("gui-bai")]
    public async Task<IActionResult> SubmitReview(
        int? categoryId = null,
        string? region = null,
        CancellationToken ct = default)
    {
        var model = new SubmitReviewViewModel
        {
            CategoryId = categoryId is > 0 ? categoryId : null,
            Region = RegionLabels.TryNormalize(region, out var validRegion) ? validRegion : string.Empty
        };

        await PopulateReviewOptionsAsync(model, ct);
        return View(model);
    }

    [AllowAnonymous]
    [HttpPost("gui-bai")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.SubmitReview)]
    public async Task<IActionResult> SubmitReview(SubmitReviewViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateReviewOptionsAsync(model, ct);
            return View(model);
        }

        try
        {
            var userId = User.Identity?.IsAuthenticated == true
                ? User.FindFirstValue(ClaimTypes.NameIdentifier)
                : null;

            var placeId = await _touristPostService.SubmitAsync(model, userId, ct);
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            _logger.LogInformation(
                "Received tourist review submission {PlaceId} from {IpAddress}.",
                placeId,
                ipAddress);

            TempData[SubmittedReviewTitleKey] = model.Title.Trim();
            return RedirectToAction(nameof(SubmitReviewSuccess));
        }
        catch (TouristPostValidationException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            await PopulateReviewOptionsAsync(model, ct);
            return View(model);
        }
    }

    [AllowAnonymous]
    [HttpGet("gui-bai/hoan-tat")]
    public IActionResult SubmitReviewSuccess()
    {
        ViewData["SubmittedReviewTitle"] = TempData[SubmittedReviewTitleKey] as string;
        return View();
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

    private async Task PopulateReviewOptionsAsync(SubmitReviewViewModel model, CancellationToken ct)
    {
        model.Categories = await _placeService.GetCategoryOptionsAsync(includeEmpty: true, ct);
        model.Regions = PlaceViewModelFactory.ToRegionOptions();
    }
}
