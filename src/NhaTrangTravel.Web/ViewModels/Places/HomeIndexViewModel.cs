namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed class HomeIndexViewModel
{
    public IReadOnlyList<PlaceCardViewModel> FeaturedPlaces { get; init; } = Array.Empty<PlaceCardViewModel>();

    public IReadOnlyList<RegionCardViewModel> Regions { get; init; } = Array.Empty<RegionCardViewModel>();

    public IReadOnlyList<CategoryOption> Categories { get; init; } = Array.Empty<CategoryOption>();

    public int TotalPublishedPlaces { get; init; }
}
