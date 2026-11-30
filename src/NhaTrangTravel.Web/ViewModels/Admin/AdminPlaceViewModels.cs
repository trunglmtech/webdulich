using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Web.ViewModels.Admin;

/// <summary>
/// ViewModel cho trang danh sách quản trị địa điểm (<c>/Admin/Places</c>).
/// </summary>
public sealed class AdminPlaceIndexViewModel
{
    public PagedResult<Place> Places { get; init; } =
        new(Array.Empty<Place>(), 0, 1, AdminPlaceQuery.DefaultPageSize);

    public AdminPlaceQuery Query { get; init; } = new();

    public IReadOnlyList<CategoryOption> Categories { get; init; } = Array.Empty<CategoryOption>();

    public IReadOnlyList<RegionOption> Regions { get; init; } = Array.Empty<RegionOption>();

    public DateTime NowUtc { get; init; } = DateTime.UtcNow;

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Query.Keyword)
        || (Query.CategoryId.HasValue && Query.CategoryId.Value > 0)
        || !string.IsNullOrWhiteSpace(Query.Region)
        || !string.IsNullOrWhiteSpace(Query.ApprovalStatus)
        || !string.IsNullOrWhiteSpace(Query.OwnerType);
}
