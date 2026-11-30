using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Cài đặt <see cref="ICategoryService"/> dùng EF Core.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>
/// <b>PlaceCount</b>: đếm toàn bộ bản ghi trong bảng <c>Places</c> có <c>CategoryId</c> khớp
/// (gồm cả địa điểm quản trị và bài đánh giá du khách ở mọi trạng thái kiểm duyệt) để khớp chặt
/// với ràng buộc khóa ngoại <c>FK_Places_Categories (ON DELETE NO ACTION)</c>.
/// </item>
/// <item>
/// <b>Slug khi sửa tên</b>: khi tên danh mục thay đổi, hệ thống tự động sinh lại slug duy nhất
/// bằng <see cref="ISlugService"/> (gắn hậu tố <c>-2</c>, <c>-3</c>... nếu trùng). Khi tên không đổi,
/// slug hiện tại được giữ nguyên.
/// </item>
/// </list>
/// </remarks>
public sealed partial class CategoryService : ICategoryService
{
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;
    private const int SqlForeignKeyViolation = 547;
    private const int MaxSlugLength = 120;

    private readonly ApplicationDbContext _db;
    private readonly ISlugService _slugService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(
        ApplicationDbContext db,
        ISlugService slugService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<CategoryService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _slugService = slugService ?? throw new ArgumentNullException(nameof(slugService));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<CategoryListItem>> GetAllWithPlaceCountAsync(CancellationToken ct = default)
    {
        return await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryListItem
            {
                Id = c.Id,
                Name = c.Name,
                Slug = c.Slug,
                Description = c.Description,
                DisplayOrder = c.DisplayOrder,
                PlaceCount = c.Places.Count,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            })
            .ToListAsync(ct);
    }

    public Task<int> GetCountAsync(CancellationToken ct = default)
    {
        return _db.Categories.AsNoTracking().CountAsync(ct);
    }

    public Task<Category?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    public async Task<int> CreateAsync(CategoryFormModel model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var trimmedName = model.Name.Trim();
        var trimmedDescription = string.IsNullOrWhiteSpace(model.Description)
            ? null
            : model.Description.Trim();

        await EnsureUniqueNameAsync(trimmedName, excludeCategoryId: null, ct);

        var slug = await GenerateUniqueCategorySlugAsync(trimmedName, excludeCategoryId: null, ct);
        var now = DateTime.UtcNow;

        var entity = new Category
        {
            Name = trimmedName,
            Slug = slug,
            Description = trimmedDescription,
            DisplayOrder = model.DisplayOrder,
            CreatedAt = now
        };

        _db.Categories.Add(entity);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx &&
                                           (sqlEx.Number == SqlUniqueIndexViolation || sqlEx.Number == SqlUniqueConstraintViolation))
        {
            throw MapDuplicateException(sqlEx, ex);
        }

        _logger.LogInformation(
            "Admin {AdminUser} created category {CategoryId} ({CategoryName}, slug: {Slug}).",
            GetCurrentAdminName(),
            entity.Id,
            entity.Name,
            entity.Slug);

        return entity.Id;
    }

    public async Task<bool> UpdateAsync(int id, CategoryFormModel model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);

        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return false;
        }

        var trimmedName = model.Name.Trim();
        var trimmedDescription = string.IsNullOrWhiteSpace(model.Description)
            ? null
            : model.Description.Trim();

        await EnsureUniqueNameAsync(trimmedName, excludeCategoryId: id, ct);

        var nameChanged = !string.Equals(entity.Name, trimmedName, StringComparison.Ordinal);
        if (nameChanged)
        {
            entity.Slug = await GenerateUniqueCategorySlugAsync(trimmedName, excludeCategoryId: id, ct);
        }

        entity.Name = trimmedName;
        entity.Description = trimmedDescription;
        entity.DisplayOrder = model.DisplayOrder;
        entity.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx &&
                                           (sqlEx.Number == SqlUniqueIndexViolation || sqlEx.Number == SqlUniqueConstraintViolation))
        {
            throw MapDuplicateException(sqlEx, ex);
        }

        _logger.LogInformation(
            "Admin {AdminUser} updated category {CategoryId} ({CategoryName}, slug: {Slug}).",
            GetCurrentAdminName(),
            entity.Id,
            entity.Name,
            entity.Slug);

        return true;
    }

    public async Task<CategoryDeleteResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null)
        {
            return CategoryDeleteResult.NotFound();
        }

        var placeCount = await _db.Places
            .AsNoTracking()
            .CountAsync(p => p.CategoryId == id, ct);

        if (placeCount > 0)
        {
            return CategoryDeleteResult.HasPlaces(placeCount);
        }

        _db.Categories.Remove(entity);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sqlEx &&
                                           sqlEx.Number == SqlForeignKeyViolation)
        {
            var currentCount = await _db.Places
                .AsNoTracking()
                .CountAsync(p => p.CategoryId == id, ct);
            return CategoryDeleteResult.HasPlaces(Math.Max(1, currentCount));
        }

        _logger.LogInformation(
            "Admin {AdminUser} deleted category {CategoryId} ({CategoryName}).",
            GetCurrentAdminName(),
            entity.Id,
            entity.Name);

        return CategoryDeleteResult.Ok();
    }

    private async Task EnsureUniqueNameAsync(string trimmedName, int? excludeCategoryId, CancellationToken ct)
    {
        var isRelational = _db.Database.IsRelational();
        var exactExists = isRelational
            ? await _db.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => (!excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value) &&
                         EF.Functions.Collate(c.Name, AuthService.CaseInsensitiveCollation) == trimmedName,
                    ct)
            : await _db.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => (!excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value) &&
                         string.Equals(c.Name, trimmedName, StringComparison.OrdinalIgnoreCase),
                    ct);

        if (exactExists)
        {
            throw new DuplicateCategoryException(
                nameof(CategoryFormModel.Name),
                "Tên danh mục đã tồn tại. Vui lòng chọn tên khác.");
        }

        // Kiểm tra trùng tên không phân biệt hoa thường và dấu tiếng Việt (ví dụ: "Biển đảo" vs "bien dao").
        var targetNormalized = NormalizeNameForDuplicateCheck(trimmedName);
        var existingNames = await _db.Categories
            .AsNoTracking()
            .Where(c => !excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value)
            .Select(c => c.Name)
            .ToListAsync(ct);

        if (existingNames.Any(existing =>
                string.Equals(NormalizeNameForDuplicateCheck(existing), targetNormalized, StringComparison.Ordinal)))
        {
            throw new DuplicateCategoryException(
                nameof(CategoryFormModel.Name),
                "Tên danh mục đã tồn tại (trùng tên khi bỏ dấu/hoa thường). Vui lòng chọn tên khác.");
        }
    }

    private async Task<string> GenerateUniqueCategorySlugAsync(
        string name,
        int? excludeCategoryId,
        CancellationToken ct)
    {
        var baseSlug = _slugService.Slugify(name);
        if (baseSlug.Length > MaxSlugLength - 10)
        {
            baseSlug = baseSlug[..(MaxSlugLength - 10)].TrimEnd('-');
        }

        if (string.IsNullOrEmpty(baseSlug))
        {
            baseSlug = "danh-muc";
        }

        var prefix = baseSlug + "-";

        var existingSlugs = await _db.Categories
            .AsNoTracking()
            .Where(c => (!excludeCategoryId.HasValue || c.Id != excludeCategoryId.Value) &&
                        (c.Slug == baseSlug || c.Slug.StartsWith(prefix)))
            .Select(c => c.Slug)
            .ToListAsync(ct);

        if (existingSlugs.Count == 0)
        {
            return baseSlug;
        }

        var taken = new HashSet<string>(existingSlugs, StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(baseSlug))
        {
            return baseSlug;
        }

        var suffix = 2;
        while (taken.Contains($"{baseSlug}-{suffix}"))
        {
            suffix++;
        }

        return $"{baseSlug}-{suffix}";
    }

    private static string NormalizeNameForDuplicateCheck(string input)
    {
        var collapsed = MultiWhitespaceRegex().Replace(input.Trim(), " ")
            .Replace('đ', 'd')
            .Replace('Đ', 'd')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(collapsed.Length);
        foreach (var ch in collapsed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString()
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant();
    }

    private static DuplicateCategoryException MapDuplicateException(SqlException sqlEx, DbUpdateException inner)
    {
        if (sqlEx.Message.Contains("UQ_Categories_Slug", StringComparison.OrdinalIgnoreCase))
        {
            return new DuplicateCategoryException(
                nameof(CategoryFormModel.Name),
                "Slug danh mục bị trùng do thao tác đồng thời. Vui lòng thử lại.",
                inner);
        }

        return new DuplicateCategoryException(
            nameof(CategoryFormModel.Name),
            "Tên danh mục đã tồn tại. Vui lòng chọn tên khác.",
            inner);
    }

    private string GetCurrentAdminName()
    {
        return _httpContextAccessor.HttpContext?.User?.Identity?.Name ?? "system";
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
