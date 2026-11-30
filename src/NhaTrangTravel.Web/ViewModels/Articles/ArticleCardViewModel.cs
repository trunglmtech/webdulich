using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Articles;

public sealed class ArticleCardViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string? Summary { get; init; }
    public string? ImageUrl { get; init; }
    public string RegionKey { get; init; } = RegionLabels.NhaTrangKey;
    public string RegionLabel { get; init; } = string.Empty;
    public string? CategoryName { get; init; }
    public string AuthorName { get; init; } = string.Empty;
    public bool IsFeatured { get; init; }
    public bool IsHot { get; init; }
    public DateTime? BoostUntil { get; init; }
    public string? BoostUntilVietnamDateText =>
        IsHot && BoostUntil.HasValue
            ? ArticleDonateGuideViewModel.FormatVietnamDate(BoostUntil.Value)
            : null;
    public DateTime CreatedAt { get; init; }

    public static ArticleCardViewModel FromArticle(Article article, DateTime utcNow) =>
        new()
        {
            Id = article.Id,
            Title = article.Title,
            Slug = article.Slug,
            Summary = article.Summary,
            ImageUrl = article.ImageUrl,
            RegionKey = article.Region,
            RegionLabel = RegionLabels.GetLabel(article.Region),
            CategoryName = article.Category?.Name,
            AuthorName = article.AuthorName,
            IsFeatured = article.IsFeatured,
            IsHot = article.BoostUntil.HasValue && article.BoostUntil.Value > utcNow,
            BoostUntil = article.BoostUntil,
            CreatedAt = article.CreatedAt
        };
}
