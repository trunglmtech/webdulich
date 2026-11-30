using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;

namespace NhaTrangTravel.Web.Services;

/// <summary>
/// Chuyển tiêu đề tiếng Việt có dấu thành slug ASCII viết thường không dấu và đảm bảo duy nhất trên bảng <c>Places</c>.
/// </summary>
public sealed partial class VietnameseSlugService : ISlugService
{
    private const int MaxBaseSlugLength = 160;
    private const string FallbackSlug = "dia-diem";

    private readonly ApplicationDbContext _db;

    public VietnameseSlugService(ApplicationDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public string Slugify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return FallbackSlug;
        }

        // Chữ 'đ'/'Đ' không tự tách dấu khi chuẩn hóa FormD nên cần ánh xạ trực tiếp trước.
        var normalized = input
            .Trim()
            .Replace('đ', 'd')
            .Replace('Đ', 'd')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        var ascii = sb.ToString()
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant();

        var slug = NonAlphanumericRegex().Replace(ascii, "-").Trim('-');
        if (string.IsNullOrEmpty(slug))
        {
            return FallbackSlug;
        }

        if (slug.Length > MaxBaseSlugLength)
        {
            slug = slug[..MaxBaseSlugLength].TrimEnd('-');
            if (string.IsNullOrEmpty(slug))
            {
                return FallbackSlug;
            }
        }

        return slug;
    }

    public async Task<string> GenerateUniquePlaceSlugAsync(string title, CancellationToken ct = default)
    {
        var baseSlug = Slugify(title);
        var prefix = baseSlug + "-";

        var existingSlugs = await _db.Places
            .AsNoTracking()
            .Where(p => p.Slug == baseSlug || p.Slug.StartsWith(prefix))
            .Select(p => p.Slug)
            .ToListAsync(ct);

        return ResolveUniqueSlug(baseSlug, existingSlugs);
    }

    public async Task<string> GenerateUniqueArticleSlugAsync(string title, CancellationToken ct = default)
    {
        var baseSlug = Slugify(title);
        var prefix = baseSlug + "-";

        var existingSlugs = await _db.Articles
            .AsNoTracking()
            .Where(a => a.Slug == baseSlug || a.Slug.StartsWith(prefix))
            .Select(a => a.Slug)
            .ToListAsync(ct);

        return ResolveUniqueSlug(baseSlug, existingSlugs);
    }

    private static string ResolveUniqueSlug(string baseSlug, List<string> existingSlugs)
    {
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

    [GeneratedRegex(@"[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlphanumericRegex();
}
