namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed class PlaceCardViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Slug { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string? ImageUrl { get; init; }

    public string RegionLabel { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public int? Rating { get; init; }

    public double? AverageRating { get; init; }

    public int ReviewCount { get; init; }

    public int ViewCount { get; init; }

    public bool IsHot { get; init; }

    public DateTime? BoostUntil { get; init; }
}
