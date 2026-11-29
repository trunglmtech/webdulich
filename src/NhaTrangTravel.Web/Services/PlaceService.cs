using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.Services;

public sealed class PlaceService : IPlaceService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _timeProvider;

    [ActivatorUtilitiesConstructor]
    public PlaceService(ApplicationDbContext db)
        : this(db, TimeProvider.System)
    {
    }

    public PlaceService(ApplicationDbContext db, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<Place>> GetPagedAsync(PlaceQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = Math.Max(query.Page, 1);
        // Clamp PageSize chặt trong đoạn [1, 48] để ngăn giá trị <= 0 hoặc quá lớn gây tải truy vấn.
        var pageSize = Math.Clamp(query.PageSize, 1, PlaceQuery.MaxPageSize);

        var placesQuery = PublicPlaces();

        if (query.CategoryId.HasValue)
        {
            placesQuery = placesQuery.Where(p => p.CategoryId == query.CategoryId.Value);
        }

        // Lọc khu vực theo RegionType: nếu đầu vào null/rỗng/không hợp lệ thì bỏ qua filter (fallback "tất cả").
        if (RegionLabels.TryNormalize(query.Region, out var normalizedRegion))
        {
            placesQuery = placesQuery.Where(p => p.Region == normalizedRegion);
        }

        var keyword = query.Keyword?.Trim();
        if (!string.IsNullOrEmpty(keyword))
        {
            var pattern = BuildLikePattern(keyword);
            placesQuery = placesQuery.Where(p =>
                EF.Functions.Like(p.Name, pattern, @"\") ||
                EF.Functions.Like(p.Summary, pattern, @"\") ||
                EF.Functions.Like(p.Description, pattern, @"\"));
        }

        var totalCount = await placesQuery.CountAsync(ct);

        // Tính skip bằng long để chặn tràn số nguyên (int overflow) khi page rất lớn (vd: int.MaxValue).
        var skip = (long)(page - 1) * pageSize;
        if (skip >= totalCount)
        {
            return new PagedResult<Place>(Array.Empty<Place>(), totalCount, page, pageSize);
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var items = await ApplyPriorityOrdering(placesQuery, nowUtc)
            .Skip((int)skip)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<Place>(items, totalCount, page, pageSize);
    }

    public Task<Place?> GetPublishedByIdAsync(int id, CancellationToken ct = default)
    {
        return PublicPlaces()
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<IReadOnlyList<Place>> GetFeaturedForHomeAsync(int limit, CancellationToken ct = default)
    {
        if (limit <= 0)
        {
            return Array.Empty<Place>();
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Lấy cả bài đang HOT (BoostUntil > nowUtc, kể cả khi IsFeatured = false) lẫn bài nổi bật (IsFeatured = true).
        var homeQuery = PublicPlaces()
            .Where(p => p.IsFeatured || (p.BoostUntil != null && p.BoostUntil > nowUtc));

        return await ApplyPriorityOrdering(homeQuery, nowUtc)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Place>> GetRelatedAsync(int placeId, int limit, CancellationToken ct = default)
    {
        if (limit <= 0)
        {
            return Array.Empty<Place>();
        }

        var categoryId = await _db.Places
            .AsNoTracking()
            .Where(p => p.Id == placeId && p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved)
            .Select(p => (int?)p.CategoryId)
            .FirstOrDefaultAsync(ct);

        if (!categoryId.HasValue)
        {
            return Array.Empty<Place>();
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var relatedQuery = PublicPlaces()
            .Where(p => p.CategoryId == categoryId.Value && p.Id != placeId);

        return await ApplyPriorityOrdering(relatedQuery, nowUtc)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<bool> IncrementViewCountAsync(int id, CancellationToken ct = default)
    {
        // Chấp nhận tăng trực tiếp không cache theo phạm vi PR #11 (F5 sẽ tăng lượt xem).
        if (_db.Database.IsRelational())
        {
            var affected = await _db.Places
                .Where(p => p.Id == id && p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.ViewCount, p => p.ViewCount + 1), ct);
            return affected > 0;
        }

        // EF Core InMemory provider không hỗ trợ ExecuteUpdateAsync nên dùng fallback an toàn cho môi trường test.
        var place = await _db.Places
            .FirstOrDefaultAsync(
                p => p.Id == id && p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved,
                ct);

        if (place is null)
        {
            return false;
        }

        place.ViewCount += 1;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public Task<IReadOnlyList<CategoryOption>> GetCategoryOptionsAsync(CancellationToken ct = default) =>
        GetCategoryOptionsAsync(includeEmpty: false, ct);

    public async Task<IReadOnlyList<CategoryOption>> GetCategoryOptionsAsync(bool includeEmpty, CancellationToken ct = default)
    {
        IQueryable<Category> query = _db.Categories.AsNoTracking();

        if (!includeEmpty)
        {
            query = query.Where(c => c.Places.Any(p => p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved));
        }

        return await query
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name, c.Slug))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<RegionType, int>> GetRegionCountsAsync(CancellationToken ct = default)
    {
        var rawCounts = await _db.Places
            .AsNoTracking()
            .Where(p => p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved)
            .GroupBy(p => p.Region)
            .Select(g => new { Region = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var result = new Dictionary<RegionType, int>(RegionLabels.All.Count);
        foreach (var option in RegionLabels.All)
        {
            result[option.Region] = 0;
        }

        foreach (var item in rawCounts)
        {
            if (RegionLabels.TryParse(item.Region, out var regionType))
            {
                result[regionType] = result.GetValueOrDefault(regionType) + item.Count;
            }
        }

        return result;
    }

    /// <summary>
    /// Quy tắc truy vấn công khai bắt buộc (bảo toàn INV-3):
    /// chỉ trả bản ghi đã xuất bản và đã được duyệt.
    /// </summary>
    private IQueryable<Place> PublicPlaces() =>
        _db.Places
            .AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved);

    private static IOrderedQueryable<Place> ApplyPriorityOrdering(IQueryable<Place> query, DateTime nowUtc)
    {
        // Tránh bẫy NULL / hết hạn của LINQ & SQL: KHÔNG dùng OrderByDescending(p => p.BoostUntil)
        // vì giá trị NULL hoặc mốc BoostUntil <= nowUtc sẽ bị xếp sai ưu tiên so với bài không boost.
        // Biểu thức boolean (BoostUntil != null && BoostUntil > nowUtc) đảm bảo chỉ bài đang còn hạn HOT mới đứng đầu.
        return query
            .OrderByDescending(p => p.BoostUntil != null && p.BoostUntil > nowUtc)
            .ThenByDescending(p => p.IsFeatured)
            .ThenByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id);
    }

    private static string BuildLikePattern(string keyword)
    {
        var escaped = keyword
            .Replace(@"\", @"\\")
            .Replace("%", @"\%")
            .Replace("_", @"\_")
            .Replace("[", @"\[");
        return $"%{escaped}%";
    }
}
