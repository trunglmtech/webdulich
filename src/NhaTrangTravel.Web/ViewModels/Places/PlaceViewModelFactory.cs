using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.ViewModels.Places;

/// <summary>
/// Ánh xạ dữ liệu từ thực thể <see cref="Place"/> / <see cref="Category"/> sang các ViewModel công khai.
/// </summary>
public static class PlaceViewModelFactory
{
    private static readonly IReadOnlyDictionary<RegionType, (string Tagline, string Description)> RegionCopy =
        new Dictionary<RegionType, (string Tagline, string Description)>
        {
            [RegionType.NhaTrang] = (
                "Trung tâm thành phố biển",
                "Đường biển Trần Phú, chợ Đầm, Nhà thờ Núi, Chùa Long Sơn và nhịp sống phố biển sôi động."),
            [RegionType.BacNhaTrang] = (
                "Di sản & Thắng cảnh phía Bắc",
                "Tháp Bà Ponagar cổ kính, danh thắng Hòn Chồng, làng chài và cung đường ven biển bình yên."),
            [RegionType.NamNhaTrang] = (
                "Đảo ngọc & Vịnh san hô phía Nam",
                "Hòn Mun, Hòn Tằm, VinWonders, Bãi Dài và những hòn đảo hoang sơ xanh ngọc."),
            [RegionType.TayNhaTrang] = (
                "Thiên nhiên & Sinh thái phía Tây",
                "Thác Yang Bay, rừng núi sinh thái, suối khoáng nóng và trải nghiệm xanh mát gần thiên nhiên.")
        };

    public static PlaceCardViewModel ToCard(
        Place place,
        DateTime? nowUtc = null,
        PlaceRatingSummary? ratingSummary = null)
    {
        ArgumentNullException.ThrowIfNull(place);
        var currentUtc = nowUtc ?? DateTime.UtcNow;

        return new PlaceCardViewModel
        {
            Id = place.Id,
            Name = place.Name,
            Slug = place.Slug,
            Summary = place.Summary,
            ImageUrl = NormalizeImageUrl(place.ImageUrl),
            RegionLabel = ResolveRegionLabel(place.Region),
            CategoryName = place.Category?.Name ?? string.Empty,
            Rating = place.Rating,
            AverageRating = ratingSummary?.Average,
            ReviewCount = ratingSummary?.Count ?? 0,
            ViewCount = place.ViewCount,
            IsHot = IsBoostActive(place.BoostUntil, currentUtc),
            BoostUntil = place.BoostUntil
        };
    }

    public static IReadOnlyList<PlaceCardViewModel> ToCards(
        IEnumerable<Place> places,
        DateTime? nowUtc = null,
        IReadOnlyDictionary<int, PlaceRatingSummary>? ratingSummaries = null)
    {
        ArgumentNullException.ThrowIfNull(places);
        var currentUtc = nowUtc ?? DateTime.UtcNow;
        return places
            .Select(p => ToCard(
                p,
                currentUtc,
                ratingSummaries is not null && ratingSummaries.TryGetValue(p.Id, out var summary)
                    ? summary
                    : null))
            .ToList();
    }

    public static PlaceListViewModel ToListViewModel(
        PagedResult<Place> paged,
        string? keyword,
        int? categoryId,
        string? rawRegion,
        IReadOnlyList<CategoryOption> categories,
        DateTime? nowUtc = null,
        IReadOnlyDictionary<int, PlaceRatingSummary>? ratingSummaries = null)
    {
        ArgumentNullException.ThrowIfNull(paged);
        ArgumentNullException.ThrowIfNull(categories);

        var currentUtc = nowUtc ?? DateTime.UtcNow;
        var normalizedRegion = RegionLabels.TryNormalize(rawRegion, out var validKey) ? validKey : null;
        var trimmedKeyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();

        return new PlaceListViewModel
        {
            Items = ToCards(paged.Items, currentUtc, ratingSummaries),
            TotalCount = paged.TotalCount,
            Page = paged.Page,
            PageSize = paged.PageSize,
            TotalPages = paged.TotalPages,
            HasPrevious = paged.HasPrevious,
            HasNext = paged.HasNext,
            Keyword = trimmedKeyword,
            CategoryId = categoryId,
            Region = normalizedRegion,
            Categories = categories,
            Regions = ToRegionOptions()
        };
    }

    public static PlaceDetailViewModel ToDetailViewModel(
        Place place,
        IEnumerable<Place> related,
        DateTime? nowUtc = null,
        int? viewCountOverride = null,
        IReadOnlyList<PlaceReviewItem>? reviews = null,
        PlaceRatingSummary? ratingSummary = null,
        Review? myReview = null,
        IReadOnlyDictionary<int, PlaceRatingSummary>? relatedRatingSummaries = null)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(related);

        var currentUtc = nowUtc ?? DateTime.UtcNow;
        var normalizedRegionKey = RegionLabels.TryNormalize(place.Region, out var validKey)
            ? validKey
            : RegionLabels.NhaTrangKey;

        return new PlaceDetailViewModel
        {
            Id = place.Id,
            Name = place.Name,
            Slug = place.Slug,
            Summary = place.Summary,
            Description = place.Description,
            Address = place.Address,
            ImageUrl = NormalizeImageUrl(place.ImageUrl),
            OpeningHours = place.OpeningHours,
            TicketPrice = place.TicketPrice,
            ViewCount = viewCountOverride ?? place.ViewCount,
            CategoryId = place.CategoryId,
            CategoryName = place.Category?.Name ?? string.Empty,
            RegionKey = normalizedRegionKey,
            RegionLabel = ResolveRegionLabel(normalizedRegionKey),
            Rating = place.Rating,
            OwnerType = place.OwnerType,
            AuthorName = place.AuthorName,
            IsHot = IsBoostActive(place.BoostUntil, currentUtc),
            BoostUntil = place.BoostUntil,
            CreatedAt = place.CreatedAt,
            Related = ToCards(related, currentUtc, relatedRatingSummaries),
            DonationTotal = place.DonationTotal,
            CanDonate = string.Equals(place.OwnerType, OwnerTypes.Tourist, StringComparison.OrdinalIgnoreCase)
                && place.IsPublished
                && string.Equals(place.ApprovalStatus, ApprovalStatuses.Approved, StringComparison.OrdinalIgnoreCase),
            Reviews = reviews ?? Array.Empty<PlaceReviewItem>(),
            AverageRating = ratingSummary?.Average,
            ReviewCount = ratingSummary?.Count ?? 0,
            MyReview = myReview
        };
    }

    public static HomeIndexViewModel ToHomeViewModel(
        IEnumerable<Place> featuredPlaces,
        IReadOnlyList<CategoryOption> categories,
        IReadOnlyDictionary<RegionType, int> regionCounts,
        DateTime? nowUtc = null,
        IReadOnlyDictionary<int, PlaceRatingSummary>? ratingSummaries = null)
    {
        ArgumentNullException.ThrowIfNull(featuredPlaces);
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(regionCounts);

        var currentUtc = nowUtc ?? DateTime.UtcNow;

        var regions = RegionLabels.All
            .Select(option =>
            {
                var copy = RegionCopy[option.Region];
                var count = regionCounts.TryGetValue(option.Region, out var value) ? value : 0;
                return new RegionCardViewModel(option.Key, option.Label, copy.Tagline, copy.Description, count);
            })
            .ToList();

        var totalPublishedPlaces = regions.Sum(r => r.PlaceCount);

        return new HomeIndexViewModel
        {
            FeaturedPlaces = ToCards(featuredPlaces, currentUtc, ratingSummaries),
            Regions = regions,
            Categories = categories,
            TotalPublishedPlaces = totalPublishedPlaces
        };
    }

    public static IReadOnlyList<CategoryOption> ToCategoryOptions(IEnumerable<Category> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return categories
            .Select(c => new CategoryOption(c.Id, c.Name, c.Slug))
            .ToList();
    }

    public static IReadOnlyList<RegionOption> ToRegionOptions() =>
        RegionLabels.All
            .Select(r => new RegionOption(r.Key, r.Label))
            .ToList();

    public static bool IsBoostActive(DateTime? boostUntil, DateTime nowUtc) =>
        boostUntil.HasValue && boostUntil.Value > nowUtc;

    private static string ResolveRegionLabel(string? regionKey)
    {
        var label = RegionLabels.GetLabel(regionKey);
        return string.IsNullOrEmpty(label) ? RegionLabels.GetLabel(RegionType.NhaTrang) : label;
    }

    private static string? NormalizeImageUrl(string? imageUrl) =>
        string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
}
