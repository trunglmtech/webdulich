using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Admin;

public sealed class AdminArticleListItemViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string AuthorName { get; init; } = string.Empty;
    public string? AuthorEmail { get; init; }
    public string RegionLabel { get; init; } = string.Empty;
    public string? CategoryName { get; init; }
    public string Status { get; init; } = ArticleStatuses.Pending;
    public DateTime CreatedAt { get; init; }

    public static AdminArticleListItemViewModel FromArticle(Article article) =>
        new()
        {
            Id = article.Id,
            Title = article.Title,
            Slug = article.Slug,
            AuthorName = article.AuthorName,
            AuthorEmail = article.AuthorEmail,
            RegionLabel = RegionLabels.GetLabel(article.Region),
            CategoryName = article.Category?.Name,
            Status = article.Status,
            CreatedAt = article.CreatedAt
        };
}

public sealed class AdminArticleListViewModel
{
    public IReadOnlyList<AdminArticleListItemViewModel> Items { get; init; } = Array.Empty<AdminArticleListItemViewModel>();
    public string StatusFilter { get; init; } = ArticleStatuses.Pending;
    public int PendingCount { get; init; }
    public int TotalCount { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public int TotalPages { get; init; }
}

public sealed class AdminArticleDetailViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string? Summary { get; init; }
    public string Content { get; init; } = string.Empty;
    public string? ImageUrl { get; init; }
    public string RegionLabel { get; init; } = string.Empty;
    public string? CategoryName { get; init; }
    public string AuthorName { get; init; } = string.Empty;
    public string? AuthorEmail { get; init; }
    public string Status { get; init; } = ArticleStatuses.Pending;
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }

    public static AdminArticleDetailViewModel FromArticle(Article article) =>
        new()
        {
            Id = article.Id,
            Title = article.Title,
            Slug = article.Slug,
            Summary = article.Summary,
            Content = article.Content,
            ImageUrl = article.ImageUrl,
            RegionLabel = RegionLabels.GetLabel(article.Region),
            CategoryName = article.Category?.Name,
            AuthorName = article.AuthorName,
            AuthorEmail = article.AuthorEmail,
            Status = article.Status,
            CreatedAt = article.CreatedAt,
            UpdatedAt = article.UpdatedAt
        };
}
