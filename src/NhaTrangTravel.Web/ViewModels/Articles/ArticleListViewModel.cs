using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Articles;

public sealed class ArticleListViewModel
{
    public IReadOnlyList<ArticleCardViewModel> Items { get; init; } = Array.Empty<ArticleCardViewModel>();
    public IReadOnlyList<Category> Categories { get; init; } = Array.Empty<Category>();
    public IReadOnlyList<RegionLabels.RegionOption> Regions { get; init; } = RegionLabels.All;
    public string? Keyword { get; init; }
    public int? CategoryId { get; init; }
    public string? Region { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 9;
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
