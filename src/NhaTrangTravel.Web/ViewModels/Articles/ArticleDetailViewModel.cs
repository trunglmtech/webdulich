using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Articles;

public sealed class ArticleDetailViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string? Summary { get; init; }
    public string Content { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public string RegionKey { get; init; } = RegionLabels.NhaTrangKey;
    public string RegionLabel { get; init; } = string.Empty;
    public string? CategoryName { get; init; }
    public string AuthorName { get; init; } = string.Empty;
    public bool IsFeatured { get; init; }
    public bool IsHot { get; init; }
    public DateTime? BoostUntil { get; init; }
    public string? BoostUntilVietnamText =>
        IsHot && BoostUntil.HasValue
            ? ArticleDonateGuideViewModel.FormatVietnamTime(BoostUntil.Value)
            : null;
    public decimal DonationTotal { get; init; }
    public bool CanDonate { get; init; }
    public int ViewCount { get; init; }
    public DateTime CreatedAt { get; init; }

    public static ArticleDetailViewModel FromArticle(Article article, DateTime utcNow) =>
        new()
        {
            Id = article.Id,
            Title = article.Title,
            Slug = article.Slug,
            Summary = article.Summary,
            Content = article.Content,
            ImageUrl = article.ImageUrl,
            RegionKey = article.Region,
            RegionLabel = RegionLabels.GetLabel(article.Region),
            CategoryName = article.Category?.Name,
            AuthorName = article.AuthorName,
            IsFeatured = article.IsFeatured,
            IsHot = article.BoostUntil.HasValue && article.BoostUntil.Value > utcNow,
            BoostUntil = article.BoostUntil,
            DonationTotal = article.DonationTotal,
            CanDonate = string.Equals(article.Status, ArticleStatuses.Approved, StringComparison.OrdinalIgnoreCase),
            ViewCount = article.ViewCount,
            CreatedAt = article.CreatedAt
        };
}
