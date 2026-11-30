using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Dịch vụ tiếp nhận, hiển thị công khai và kiểm duyệt bài viết cộng đồng trên bảng <c>Articles</c>.
/// </summary>
public sealed partial class ArticleService : IArticleService
{
    public const int MaxSlugRetryAttempts = 3;
    public const int MaxModerationPageSize = 50;
    private const int AutoSummaryMaxLength = 300;
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly ApplicationDbContext _db;
    private readonly ISlugService _slugService;
    private readonly IFileUploadService _fileUploadService;
    private readonly ILogger<ArticleService> _logger;
    private readonly Func<CancellationToken, Task<int>> _saveChangesAsync;
    private readonly Func<DbUpdateException, bool> _isSlugUniqueViolation;

    [ActivatorUtilitiesConstructor]
    public ArticleService(
        ApplicationDbContext db,
        ISlugService slugService,
        IFileUploadService fileUploadService,
        ILogger<ArticleService> logger)
        : this(db, slugService, fileUploadService, logger, null, null)
    {
    }

    internal ArticleService(
        ApplicationDbContext db,
        ISlugService slugService,
        IFileUploadService fileUploadService,
        ILogger<ArticleService> logger,
        Func<CancellationToken, Task<int>>? saveChangesAsync,
        Func<DbUpdateException, bool>? isSlugUniqueViolation)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _slugService = slugService ?? throw new ArgumentNullException(nameof(slugService));
        _fileUploadService = fileUploadService ?? throw new ArgumentNullException(nameof(fileUploadService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _saveChangesAsync = saveChangesAsync ?? (ct => _db.SaveChangesAsync(ct));
        _isSlugUniqueViolation = isSlugUniqueViolation ?? IsSlugUniqueConstraintViolation;
    }

    public async Task<int> SubmitAsync(ArticleFormModel model, string? userId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var title = model.Title?.Trim() ?? string.Empty;
        if (title.Length is < ArticleFormModel.TitleMinLength or > ArticleFormModel.TitleMaxLength)
        {
            throw new ArticleValidationException(
                nameof(ArticleFormModel.Title),
                "Tiêu đề phải từ 10 đến 200 ký tự.");
        }

        var content = model.Content?.Trim() ?? string.Empty;
        if (content.Length is < ArticleFormModel.ContentMinLength or > ArticleFormModel.ContentMaxLength)
        {
            throw new ArticleValidationException(
                nameof(ArticleFormModel.Content),
                "Nội dung bài viết phải từ 50 đến 8000 ký tự.");
        }

        var rawSummary = string.IsNullOrWhiteSpace(model.Summary) ? null : model.Summary.Trim();
        if (rawSummary is not null && rawSummary.Length > ArticleFormModel.SummaryMaxLength)
        {
            throw new ArticleValidationException(
                nameof(ArticleFormModel.Summary),
                "Tóm tắt tối đa 500 ký tự.");
        }

        if (!RegionLabels.TryParse(model.Region, out var regionType))
        {
            throw new ArticleValidationException(
                nameof(ArticleFormModel.Region),
                "Khu vực không hợp lệ. Vui lòng chọn một trong 4 khu vực của Nha Trang.");
        }

        var authorName = model.AuthorName?.Trim() ?? string.Empty;
        if (authorName.Length is < ArticleFormModel.AuthorNameMinLength or > ArticleFormModel.AuthorNameMaxLength)
        {
            throw new ArticleValidationException(
                nameof(ArticleFormModel.AuthorName),
                "Tên tác giả phải từ 3 đến 100 ký tự.");
        }

        var authorEmail = string.IsNullOrWhiteSpace(model.AuthorEmail) ? null : model.AuthorEmail.Trim();
        if (authorEmail is not null)
        {
            if (authorEmail.Length > ArticleFormModel.AuthorEmailMaxLength || !EmailValidator.IsValid(authorEmail))
            {
                throw new ArticleValidationException(
                    nameof(ArticleFormModel.AuthorEmail),
                    "Địa chỉ email không hợp lệ.");
            }
        }

        int? categoryId = null;
        if (model.CategoryId.HasValue)
        {
            if (model.CategoryId.Value <= 0)
            {
                throw new ArticleValidationException(
                    nameof(ArticleFormModel.CategoryId),
                    "Danh mục không hợp lệ.");
            }

            var categoryExists = await _db.Categories
                .AsNoTracking()
                .AnyAsync(c => c.Id == model.CategoryId.Value, ct);

            if (!categoryExists)
            {
                throw new ArticleValidationException(
                    nameof(ArticleFormModel.CategoryId),
                    "Danh mục không tồn tại.");
            }

            categoryId = model.CategoryId.Value;
        }

        var authorUserId = await ResolveAuthorUserIdAsync(userId, ct);

        string? imageUrl = null;
        if (model.ImageFile is not null)
        {
            var uploadResult = await _fileUploadService.SavePlaceImageAsync(model.ImageFile, ct);
            if (!uploadResult.Succeeded)
            {
                throw new ArticleValidationException(
                    nameof(ArticleFormModel.ImageFile),
                    uploadResult.ErrorMessage ?? "Tệp ảnh không hợp lệ.");
            }

            imageUrl = uploadResult.RelativeUrl;
        }

        try
        {
            var baseSlug = _slugService.Slugify(title);
            var initialSlug = await _slugService.GenerateUniqueArticleSlugAsync(title, ct);
            var summary = rawSummary ?? BuildSummary(content);

            var article = new Article
            {
                Title = title,
                Slug = initialSlug,
                Summary = summary,
                Content = content,
                ImageUrl = imageUrl,
                Region = RegionLabels.ToKey(regionType),
                CategoryId = categoryId,
                AuthorUserId = authorUserId,
                AuthorName = authorName,
                AuthorEmail = authorEmail,
                Status = ArticleStatuses.Pending,
                IsFeatured = false,
                DonationTotal = 0m,
                BoostUntil = null,
                ViewCount = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = null
            };

            _db.Articles.Add(article);
            await SaveWithSlugRetryAsync(article, baseSlug, ct);

            _logger.LogInformation(
                "Community article {ArticleId} created in pending status (Region={Region}, CategoryId={CategoryId}, AuthorUserId={AuthorUserId}).",
                article.Id,
                article.Region,
                article.CategoryId,
                article.AuthorUserId);

            return article.Id;
        }
        catch
        {
            if (!string.IsNullOrWhiteSpace(imageUrl))
            {
                _fileUploadService.TryDeleteUploadedFile(imageUrl);
            }

            throw;
        }
    }

    public async Task<PagedResult<Article>> GetPublishedAsync(ArticleQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, ArticleQuery.MaxPageSize);
        var nowUtc = DateTime.UtcNow;

        var articlesQuery = _db.Articles
            .AsNoTracking()
            .Include(a => a.Category)
            .Where(a => a.Status == ArticleStatuses.Approved);

        if (query.CategoryId.HasValue && query.CategoryId.Value > 0)
        {
            var categoryId = query.CategoryId.Value;
            articlesQuery = articlesQuery.Where(a => a.CategoryId == categoryId);
        }

        if (RegionLabels.TryParse(query.Region, out var regionType))
        {
            var regionKey = RegionLabels.ToKey(regionType);
            articlesQuery = articlesQuery.Where(a => a.Region == regionKey);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim().ToLowerInvariant();
            articlesQuery = articlesQuery.Where(a =>
                a.Title.ToLower().Contains(keyword)
                || (a.Summary != null && a.Summary.ToLower().Contains(keyword))
                || a.Content.ToLower().Contains(keyword)
                || a.AuthorName.ToLower().Contains(keyword));
        }

        var totalCount = await articlesQuery.CountAsync(ct);
        var skip = (long)(page - 1) * pageSize;
        if (skip >= totalCount)
        {
            return new PagedResult<Article>(Array.Empty<Article>(), totalCount, page, pageSize);
        }

        var items = await articlesQuery
            .OrderByDescending(a => a.BoostUntil != null && a.BoostUntil > nowUtc)
            .ThenByDescending(a => a.IsFeatured)
            .ThenByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((int)skip)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<Article>(items, totalCount, page, pageSize);
    }

    public Task<Article?> GetPublishedBySlugAsync(string slug, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return Task.FromResult<Article?>(null);
        }

        var normalizedSlug = slug.Trim();
        return _db.Articles
            .AsNoTracking()
            .Include(a => a.Category)
            .FirstOrDefaultAsync(
                a => a.Slug == normalizedSlug && a.Status == ArticleStatuses.Approved,
                ct);
    }

    public Task<PagedResult<Article>> GetPendingAsync(int page, int pageSize, CancellationToken ct = default)
    {
        return GetForAdminAsync(ArticleStatuses.Pending, page, pageSize, ct);
    }

    public async Task<PagedResult<Article>> GetForAdminAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(page, 1);
        var normalizedPageSize = Math.Clamp(pageSize, 1, MaxModerationPageSize);

        var query = _db.Articles
            .AsNoTracking()
            .Include(a => a.Category)
            .AsQueryable();

        var normalizedStatus = status?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(normalizedStatus)
            && !string.Equals(normalizedStatus, "all", StringComparison.Ordinal)
            && ArticleStatuses.All.Contains(normalizedStatus, StringComparer.Ordinal))
        {
            query = query.Where(a => a.Status == normalizedStatus);
        }

        var totalCount = await query.CountAsync(ct);
        var skip = (long)(normalizedPage - 1) * normalizedPageSize;
        if (skip >= totalCount)
        {
            return new PagedResult<Article>(Array.Empty<Article>(), totalCount, normalizedPage, normalizedPageSize);
        }

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((int)skip)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return new PagedResult<Article>(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public Task<Article?> GetForModerationAsync(int id, CancellationToken ct = default)
    {
        return _db.Articles
            .AsNoTracking()
            .Include(a => a.Category)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<bool> ApproveAsync(int id, string adminName, CancellationToken ct = default)
    {
        var article = await _db.Articles.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (article is null)
        {
            return false;
        }

        var moderator = string.IsNullOrWhiteSpace(adminName) ? "system" : adminName.Trim();
        var previousStatus = article.Status;

        if (string.Equals(article.Status, ArticleStatuses.Approved, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Article approve skipped (already approved): ArticleId={ArticleId}, Admin={Admin}, Status={PreviousStatus}->{NewStatus}.",
                article.Id,
                moderator,
                previousStatus,
                article.Status);
            return true;
        }

        article.Status = ArticleStatuses.Approved;
        article.UpdatedAt = DateTime.UtcNow;

        await _saveChangesAsync(ct);

        _logger.LogInformation(
            "Article approved: ArticleId={ArticleId}, Admin={Admin}, Status={PreviousStatus}->{NewStatus}.",
            article.Id,
            moderator,
            previousStatus,
            article.Status);

        return true;
    }

    public async Task<bool> RejectAsync(int id, string adminName, CancellationToken ct = default)
    {
        var article = await _db.Articles.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (article is null)
        {
            return false;
        }

        var moderator = string.IsNullOrWhiteSpace(adminName) ? "system" : adminName.Trim();
        var previousStatus = article.Status;

        if (string.Equals(article.Status, ArticleStatuses.Rejected, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Article reject skipped (already rejected): ArticleId={ArticleId}, Admin={Admin}, Status={PreviousStatus}->{NewStatus}.",
                article.Id,
                moderator,
                previousStatus,
                article.Status);
            return true;
        }

        article.Status = ArticleStatuses.Rejected;
        article.UpdatedAt = DateTime.UtcNow;

        await _saveChangesAsync(ct);

        _logger.LogInformation(
            "Article rejected: ArticleId={ArticleId}, Admin={Admin}, Status={PreviousStatus}->{NewStatus}.",
            article.Id,
            moderator,
            previousStatus,
            article.Status);

        return true;
    }

    public Task<int> GetPendingCountAsync(CancellationToken ct = default)
    {
        return _db.Articles
            .AsNoTracking()
            .CountAsync(a => a.Status == ArticleStatuses.Pending, ct);
    }

    private async Task<int?> ResolveAuthorUserIdAsync(string? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) || !int.TryParse(userId, out var parsedUserId) || parsedUserId <= 0)
        {
            return null;
        }

        var exists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == parsedUserId, ct);

        return exists ? parsedUserId : null;
    }

    private async Task SaveWithSlugRetryAsync(Article article, string baseSlug, CancellationToken ct)
    {
        var nextSuffix = ExtractNextSuffix(article.Slug, baseSlug);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _saveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException ex) when (attempt < MaxSlugRetryAttempts && _isSlugUniqueViolation(ex))
            {
                var previousSlug = article.Slug;
                article.Slug = $"{baseSlug}-{nextSuffix}";
                nextSuffix++;

                _logger.LogWarning(
                    ex,
                    "Article slug collision on '{PreviousSlug}' (retry {Attempt}/{MaxRetries}); retrying with '{NextSlug}'.",
                    previousSlug,
                    attempt + 1,
                    MaxSlugRetryAttempts,
                    article.Slug);
            }
        }
    }

    internal static bool IsSlugUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is not SqlException sqlEx)
        {
            return false;
        }

        if (sqlEx.Number is not (2601 or 2627))
        {
            return false;
        }

        return sqlEx.Message.Contains("UQ_Articles_Slug", StringComparison.OrdinalIgnoreCase)
            || sqlEx.Message.Contains("IX_Articles_Slug", StringComparison.OrdinalIgnoreCase);
    }

    private static int ExtractNextSuffix(string currentSlug, string baseSlug)
    {
        var prefix = baseSlug + "-";
        if (currentSlug.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(currentSlug[prefix.Length..], out var currentSuffix)
            && currentSuffix >= 2)
        {
            return currentSuffix + 1;
        }

        return 2;
    }

    private static string BuildSummary(string content)
    {
        var collapsed = WhitespaceRegex().Replace(content, " ").Trim();
        if (collapsed.Length <= AutoSummaryMaxLength)
        {
            return collapsed;
        }

        var truncated = collapsed[..(AutoSummaryMaxLength - 3)].TrimEnd();
        return truncated + "...";
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
