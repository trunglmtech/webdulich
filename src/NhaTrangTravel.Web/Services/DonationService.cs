using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Cài đặt <see cref="IDonationService"/> dùng <see cref="IMemoryCache"/> (khóa <c>donation:pending</c>, TTL 24 giờ)
/// để đẩy bài viết cộng đồng (<c>Articles</c>) lên trang đầu mà không cần bảng lịch sử giao dịch riêng.
/// <para>
/// Giới hạn có chủ đích (đánh đổi CLO2):
/// (1) Danh sách yêu cầu chờ bị xóa khi ứng dụng khởi động lại hoặc recycle app pool;
/// (2) Không chạy nhiều instance (scale-out) vì <see cref="IMemoryCache"/> nằm cục bộ trong bộ nhớ tiến trình;
/// (3) Không có bảng lịch sử giao dịch — chỉ lưu tổng tích lũy <c>Articles.DonationTotal</c> và hạn <c>Articles.BoostUntil</c>.
/// </para>
/// </summary>
public sealed class DonationService : IDonationService
{
    public const string PendingCacheKey = "donation:pending";
    public const int DonorNameMaxLength = 100;
    public static readonly TimeSpan PendingTtl = TimeSpan.FromHours(24);

    // Mỗi instance IMemoryCache có một đối tượng khóa riêng:
    // - Trong ứng dụng thật (IMemoryCache là singleton), mọi request/admin cùng chia sẻ đúng 1 lock -> xóa cache nguyên tử tuyệt đối.
    // - Trong unit test chạy song song với các MemoryCache tách biệt, các test không chặn nhau.
    private static readonly ConditionalWeakTable<IMemoryCache, object> CacheLocks = new();

    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DonationService> _logger;
    private readonly TimeProvider _timeProvider;

    [ActivatorUtilitiesConstructor]
    public DonationService(
        ApplicationDbContext db,
        IMemoryCache cache,
        ILogger<DonationService> logger)
        : this(db, cache, logger, TimeProvider.System)
    {
    }

    public DonationService(
        ApplicationDbContext db,
        IMemoryCache cache,
        ILogger<DonationService> logger,
        TimeProvider timeProvider)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<DonationRequest> CreatePendingRequestAsync(
        int articleId,
        int amountVnd,
        string? donorName,
        CancellationToken ct = default)
    {
        var days = DonationTiers.GetDays(amountVnd);

        var normalizedDonorName = string.IsNullOrWhiteSpace(donorName) ? null : donorName.Trim();
        if (normalizedDonorName is not null && normalizedDonorName.Length > DonorNameMaxLength)
        {
            throw new ArgumentException(
                $"Tên người ủng hộ không được vượt quá {DonorNameMaxLength} ký tự.",
                nameof(donorName));
        }

        // Chỉ cho phép donate bài viết cộng đồng đã được duyệt (Status = 'approved').
        var article = await _db.Articles
            .AsNoTracking()
            .Where(a => a.Id == articleId && a.Status == ArticleStatuses.Approved)
            .Select(a => new { a.Id, a.Title, a.Slug })
            .FirstOrDefaultAsync(ct);

        if (article is null)
        {
            throw new InvalidOperationException(
                "Chỉ hỗ trợ ủng hộ các bài viết cộng đồng đã được duyệt và đang hiển thị công khai.");
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var requestId = Guid.NewGuid();
        var request = new DonationRequest
        {
            Id = requestId,
            ArticleId = article.Id,
            ArticleTitle = article.Title,
            ArticleSlug = article.Slug,
            AmountVnd = amountVnd,
            Days = days,
            DonorName = normalizedDonorName,
            CreatedAtUtc = nowUtc,
            ReferenceCode = BuildReferenceCode(requestId)
        };

        var gate = CacheLocks.GetOrCreateValue(_cache);
        lock (gate)
        {
            var pending = GetOrCreatePendingDictionaryUnsafe(nowUtc);
            pending[request.Id] = request;
            SavePendingDictionaryUnsafe(pending);
        }

        _logger.LogInformation(
            "Created pending donation request {RequestId} (Ref={ReferenceCode}) for ArticleId={ArticleId}: Amount={AmountVnd} VND, Days={Days}.",
            request.Id,
            request.ReferenceCode,
            request.ArticleId,
            request.AmountVnd,
            request.Days);

        return request;
    }

    public Task<IReadOnlyList<DonationRequest>> GetPendingAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var gate = CacheLocks.GetOrCreateValue(_cache);
        List<DonationRequest> snapshot;

        lock (gate)
        {
            var pending = GetPendingDictionaryOrNullUnsafe(nowUtc);
            if (pending is null || pending.Count == 0)
            {
                return Task.FromResult<IReadOnlyList<DonationRequest>>(Array.Empty<DonationRequest>());
            }

            snapshot = pending.Values
                .OrderByDescending(r => r.CreatedAtUtc)
                .ThenBy(r => r.Id)
                .ToList();
        }

        return Task.FromResult<IReadOnlyList<DonationRequest>>(snapshot);
    }

    public Task<DonationRequest?> GetPendingByReferenceAsync(
        int articleId,
        string referenceCode,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (articleId <= 0 || string.IsNullOrWhiteSpace(referenceCode))
        {
            return Task.FromResult<DonationRequest?>(null);
        }

        var trimmedRef = referenceCode.Trim();
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var gate = CacheLocks.GetOrCreateValue(_cache);

        lock (gate)
        {
            var pending = GetPendingDictionaryOrNullUnsafe(nowUtc);
            if (pending is null || pending.Count == 0)
            {
                return Task.FromResult<DonationRequest?>(null);
            }

            var match = pending.Values.FirstOrDefault(r =>
                r.ArticleId == articleId &&
                string.Equals(r.ReferenceCode, trimmedRef, StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(match);
        }
    }

    public Task<int> GetPendingCountAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var gate = CacheLocks.GetOrCreateValue(_cache);

        lock (gate)
        {
            var pending = GetPendingDictionaryOrNullUnsafe(nowUtc);
            return Task.FromResult(pending?.Count ?? 0);
        }
    }

    public async Task<bool> ConfirmAsync(Guid requestId, string adminName, CancellationToken ct = default)
    {
        if (requestId == Guid.Empty)
        {
            return false;
        }

        var normalizedAdmin = string.IsNullOrWhiteSpace(adminName) ? "admin" : adminName.Trim();
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        // Bước 1 (NGUYÊN TỬ): Lấy và xóa yêu cầu khỏi cache dưới lock trước khi chạm CSDL.
        // Nếu 2 Admin bấm xác nhận cùng lúc cho cùng requestId, chỉ ĐÚNG 1 luồng lấy được bản ghi;
        // luồng còn lại nhận false ngay lập tức -> chống race condition / cộng tiền 2 lần.
        DonationRequest? request;
        var gate = CacheLocks.GetOrCreateValue(_cache);
        lock (gate)
        {
            var pending = GetPendingDictionaryOrNullUnsafe(nowUtc);
            if (pending is null || !pending.Remove(requestId, out request))
            {
                return false;
            }

            SavePendingDictionaryUnsafe(pending);
        }

        // Bước 2 (NGUYÊN TỬ): Cộng tiền và gia hạn BoostUntil trong MỘT câu UPDATE tham số hóa duy nhất trên Articles.
        decimal amount = request.AmountVnd;
        int days = request.Days;
        int affected;

        if (_db.Database.IsRelational())
        {
            affected = await _db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.Articles
                SET DonationTotal = DonationTotal + {amount},
                    BoostUntil = DATEADD(day, {days},
                        CASE WHEN BoostUntil IS NULL OR BoostUntil < SYSUTCDATETIME()
                             THEN SYSUTCDATETIME()
                             ELSE BoostUntil END),
                    UpdatedAt = SYSUTCDATETIME()
                WHERE Id = {request.ArticleId} AND Status = {ArticleStatuses.Approved}
                """, ct);
        }
        else
        {
            // Fallback cho EF Core InMemory trong môi trường test (InMemory không hỗ trợ ExecuteSql/ExecuteUpdate).
            var article = await _db.Articles
                .FirstOrDefaultAsync(a => a.Id == request.ArticleId && a.Status == ArticleStatuses.Approved, ct);

            if (article is null)
            {
                affected = 0;
            }
            else
            {
                var boostBase = article.BoostUntil is null || article.BoostUntil.Value < nowUtc
                    ? nowUtc
                    : article.BoostUntil.Value;

                article.DonationTotal += amount;
                article.BoostUntil = boostBase.AddDays(days);
                article.UpdatedAt = nowUtc;
                await _db.SaveChangesAsync(ct);
                affected = 1;
            }
        }

        if (affected <= 0)
        {
            _logger.LogWarning(
                "Donation confirmation skipped because ArticleId={ArticleId} no longer exists or is ineligible (RequestId={RequestId}, Admin={AdminName}).",
                request.ArticleId,
                request.Id,
                normalizedAdmin);
            return false;
        }

        _logger.LogInformation(
            "Confirmed donation RequestId={RequestId}, ArticleId={ArticleId}, Amount={AmountVnd} VND, Days={Days}, Admin={AdminName}.",
            request.Id,
            request.ArticleId,
            request.AmountVnd,
            request.Days,
            normalizedAdmin);

        return true;
    }

    public Task<bool> DismissAsync(Guid requestId, string adminName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (requestId == Guid.Empty)
        {
            return Task.FromResult(false);
        }

        var normalizedAdmin = string.IsNullOrWhiteSpace(adminName) ? "admin" : adminName.Trim();
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        DonationRequest? removed;
        var gate = CacheLocks.GetOrCreateValue(_cache);
        lock (gate)
        {
            var pending = GetPendingDictionaryOrNullUnsafe(nowUtc);
            if (pending is null || !pending.Remove(requestId, out removed))
            {
                return Task.FromResult(false);
            }

            SavePendingDictionaryUnsafe(pending);
        }

        _logger.LogInformation(
            "Dismissed donation RequestId={RequestId}, ArticleId={ArticleId}, Amount={AmountVnd} VND, Days={Days}, Admin={AdminName}.",
            removed.Id,
            removed.ArticleId,
            removed.AmountVnd,
            removed.Days,
            normalizedAdmin);

        return Task.FromResult(true);
    }

    private Dictionary<Guid, DonationRequest> GetOrCreatePendingDictionaryUnsafe(DateTime nowUtc)
    {
        var existing = GetPendingDictionaryOrNullUnsafe(nowUtc);
        return existing ?? new Dictionary<Guid, DonationRequest>();
    }

    private Dictionary<Guid, DonationRequest>? GetPendingDictionaryOrNullUnsafe(DateTime nowUtc)
    {
        if (!_cache.TryGetValue(PendingCacheKey, out Dictionary<Guid, DonationRequest>? pending) || pending is null)
        {
            return null;
        }

        var cutoffUtc = nowUtc - PendingTtl;
        List<Guid>? expiredKeys = null;
        foreach (var (key, item) in pending)
        {
            if (item.CreatedAtUtc <= cutoffUtc)
            {
                expiredKeys ??= new List<Guid>();
                expiredKeys.Add(key);
            }
        }

        if (expiredKeys is not null)
        {
            foreach (var expiredKey in expiredKeys)
            {
                pending.Remove(expiredKey);
            }

            SavePendingDictionaryUnsafe(pending);
        }

        return pending;
    }

    private void SavePendingDictionaryUnsafe(Dictionary<Guid, DonationRequest> pending)
    {
        if (pending.Count == 0)
        {
            _cache.Remove(PendingCacheKey);
            return;
        }

        _cache.Set(
            PendingCacheKey,
            pending,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = PendingTtl
            });
    }

    private static string BuildReferenceCode(Guid requestId) =>
        $"NT-{requestId.ToString("N")[..8].ToUpperInvariant()}";
}
