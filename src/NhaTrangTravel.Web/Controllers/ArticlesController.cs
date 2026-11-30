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
    private readonly ApplicationDbContext _db;

    public ArticlesController(IArticleService articleService, ApplicationDbContext db)
    {
        _articleService = articleService ?? throw new ArgumentNullException(nameof(articleService));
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

    private async Task PopulateFormLookupsAsync(ArticleCreateViewModel model, CancellationToken ct)
    {
        model.Categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
        model.Regions = RegionLabels.All;
    }
}
