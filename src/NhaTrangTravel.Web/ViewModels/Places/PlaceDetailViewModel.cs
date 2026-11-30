using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.ViewModels.Places;

public sealed class PlaceDetailViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Slug { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Address { get; init; } = string.Empty;

    public string? ImageUrl { get; init; }

    public string? OpeningHours { get; init; }

    public string? TicketPrice { get; init; }

    public int ViewCount { get; init; }

    public int CategoryId { get; init; }

    public string CategoryName { get; init; } = string.Empty;

    public string RegionKey { get; init; } = string.Empty;

    public string RegionLabel { get; init; } = string.Empty;

    public int? Rating { get; init; }

    public string OwnerType { get; init; } = string.Empty;

    public string? AuthorName { get; init; }

    public bool IsHot { get; init; }

    public DateTime? BoostUntil { get; init; }

    public string? BoostUntilVietnamText => IsHot && BoostUntil.HasValue
        ? DonateGuideViewModel.FormatVietnamDate(BoostUntil.Value)
        : null;

    public DateTime CreatedAt { get; init; }

    public IReadOnlyList<PlaceCardViewModel> Related { get; init; } = Array.Empty<PlaceCardViewModel>();

    public decimal DonationTotal { get; init; }

    public bool CanDonate { get; init; }

    public IReadOnlyList<PlaceReviewItem> Reviews { get; init; } = Array.Empty<PlaceReviewItem>();

    public double? AverageRating { get; init; }

    public int ReviewCount { get; init; }

    public Review? MyReview { get; init; }
}
