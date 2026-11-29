namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed class PlaceListViewModel
{
    public IReadOnlyList<PlaceCardViewModel> Items { get; init; } = Array.Empty<PlaceCardViewModel>();

    public int TotalCount { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; }

    public int TotalPages { get; init; }

    public bool HasPrevious { get; init; }

    public bool HasNext { get; init; }

    public string? Keyword { get; init; }

    public int? CategoryId { get; init; }

    public string? Region { get; init; }

    public IReadOnlyList<CategoryOption> Categories { get; init; } = Array.Empty<CategoryOption>();

    public IReadOnlyList<RegionOption> Regions { get; init; } = Array.Empty<RegionOption>();

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Keyword) ||
        CategoryId.HasValue ||
        !string.IsNullOrWhiteSpace(Region);

    public string ActiveRegionLabel =>
        string.IsNullOrWhiteSpace(Region)
            ? "Tất cả khu vực"
            : Regions.FirstOrDefault(r => string.Equals(r.Key, Region, StringComparison.OrdinalIgnoreCase))?.Label
              ?? "Tất cả khu vực";

    public PaginationViewModel ToPagination() => new()
    {
        Page = Page,
        TotalPages = TotalPages,
        HasPrevious = HasPrevious,
        HasNext = HasNext,
        Keyword = Keyword,
        CategoryId = CategoryId,
        Region = Region
    };
}
