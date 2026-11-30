using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Articles;

namespace NhaTrangTravel.Web.Controllers;

/// <summary>
/// Controller công khai cho bài viết cộng đồng trên bảng <c>Articles</c>.
/// </summary>
public sealed class ArticlesController : Controller
{
    private readonly IArticleService _articleService;
    private readonly IDonationService _donationService;
    private readonly ApplicationDbContext _db;

    public ArticlesController(
        IArticleService articleService,
        IDonationService donationService,
        ApplicationDbContext db)
    {
        _articleService = articleService ?? throw new ArgumentNullException(nameof(articleService));
        _donationService = donationService ?? throw new ArgumentNullException(nameof(donationService));
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    [HttpGet("/bai-viet")]
    public async Task<IActionResult> Index(
        string? keyword,
        int? categoryId,
        string? region,
        int page = 1,
        CancellationToken ct = default)
    {
        var normalizedRegion = RegionLabels.TryNormalize(region, out var validRegion) ? validRegion : null;
        var query = new ArticleQuery
        {
            Keyword = keyword,
            CategoryId = categoryId,
            Region = normalizedRegion,
            Page = Math.Max(page, 1),
            PageSize = ArticleQuery.DefaultPageSize
        };

        var paged = await _articleService.GetPublishedAsync(query, ct);
        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        var nowUtc = DateTime.UtcNow;
        var viewModel = new ArticleListViewModel
        {
            Items = paged.Items.Select(a => ArticleCardViewModel.FromArticle(a, nowUtc)).ToList(),
            Categories = categories,
            Regions = RegionLabels.All,
            Keyword = keyword?.Trim(),
            CategoryId = categoryId,
            Region = normalizedRegion,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages
        };

        return View(viewModel);
    }

    [HttpGet("/bai-viet/{slug}")]
    public async Task<IActionResult> Details(string slug, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return NotFound();
        }

        var article = await _articleService.GetPublishedBySlugAsync(slug, ct);
        if (article is null)
        {
            return NotFound();
        }

        return View(ArticleDetailViewModel.FromArticle(article, DateTime.UtcNow));
    }

    [HttpGet("/bai-viet/dang-bai")]
    public async Task<IActionResult> Create(CancellationToken ct = default)
    {
        var model = new ArticleCreateViewModel();
        await PopulateFormLookupsAsync(model, ct);
        return View(model);
    }

    [HttpPost("/bai-viet/dang-bai")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.SubmitArticle)]
    public async Task<IActionResult> Create(ArticleCreateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        try
        {
            await _articleService.SubmitAsync(model, userId, ct);
            TempData["ArticleSubmittedTitle"] = model.Title.Trim();
            return RedirectToAction(nameof(CreateSuccess));
        }
        catch (ArticleValidationException ex)
        {
            ModelState.AddModelError(ex.FieldName, ex.Message);
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }
    }

    [HttpGet("/bai-viet/dang-bai/hoan-tat")]
    public IActionResult CreateSuccess()
    {
        ViewData["SubmittedTitle"] = TempData["ArticleSubmittedTitle"] as string;
        return View();
    }

    [HttpGet("/bai-viet/{slug}/ung-ho")]
    public async Task<IActionResult> Donate(string slug, CancellationToken ct = default)
    {
        var article = await _articleService.GetPublishedBySlugAsync(slug, ct);
        if (article is null)
        {
            return NotFound();
        }

        var model = new ArticleDonateFormViewModel
        {
            AmountVnd = DonationTiers.All[0].AmountVnd
        };
        PopulateDonateArticleContext(model, article);
        return View(model);
    }

    [HttpPost("/bai-viet/{slug}/ung-ho")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicies.Donate)]
    public async Task<IActionResult> Donate(
        string slug,
        [Bind(nameof(ArticleDonateFormViewModel.AmountVnd), nameof(ArticleDonateFormViewModel.DonorName))] ArticleDonateFormViewModel model,
        CancellationToken ct = default)
    {
        var article = await _articleService.GetPublishedBySlugAsync(slug, ct);
        if (article is null)
        {
            return NotFound();
        }

        if (!model.AmountVnd.HasValue || !DonationTiers.IsValidAmount(model.AmountVnd.Value))
        {
            ModelState.AddModelError(
                nameof(model.AmountVnd),
                "Mức tiền ủng hộ không hợp lệ. Vui lòng chọn một trong 4 mức: 30.000đ, 50.000đ, 100.000đ hoặc 200.000đ.");
        }

        if (!ModelState.IsValid)
        {
            PopulateDonateArticleContext(model, article);
            return View(model);
        }

        try
        {
            var created = await _donationService.CreatePendingRequestAsync(
                article.Id,
                model.AmountVnd!.Value,
                model.DonorName,
                ct);

            return RedirectToAction(nameof(DonateGuide), new { slug = article.Slug, @ref = created.ReferenceCode });
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(nameof(model.DonorName), ex.Message);
            PopulateDonateArticleContext(model, article);
            return View(model);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpGet("/bai-viet/{slug}/ung-ho/huong-dan")]
    public async Task<IActionResult> DonateGuide(
        string slug,
        [FromQuery(Name = "ref")] string? referenceCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(referenceCode))
        {
            return NotFound();
        }

        var article = await _articleService.GetPublishedBySlugAsync(slug, ct);
        if (article is null)
        {
            return NotFound();
        }

        var pendingRequest = await _donationService.GetPendingByReferenceAsync(article.Id, referenceCode, ct);
        if (pendingRequest is null)
        {
            return NotFound();
        }

        return View(ArticleDonateGuideViewModel.FromRequest(pendingRequest));
    }

    private static void PopulateDonateArticleContext(ArticleDonateFormViewModel model, Article article)
    {
        var nowUtc = DateTime.UtcNow;
        var isHot = article.BoostUntil.HasValue && article.BoostUntil.Value > nowUtc;

        model.ArticleId = article.Id;
        model.ArticleTitle = article.Title;
        model.ArticleSlug = article.Slug;
        model.RegionLabel = RegionLabels.GetLabel(article.Region);
        model.CategoryName = article.Category?.Name;
        model.AuthorName = article.AuthorName;
        model.DonationTotal = article.DonationTotal;
        model.IsHot = isHot;
        model.BoostUntilVietnamText = isHot && article.BoostUntil.HasValue
            ? ArticleDonateGuideViewModel.FormatVietnamTime(article.BoostUntil.Value)
            : null;
        model.Tiers = DonationTiers.All;
    }

    private async Task PopulateFormLookupsAsync(ArticleCreateViewModel model, CancellationToken ct)
    {
        model.Categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
        model.Regions = RegionLabels.All;
    }
}
