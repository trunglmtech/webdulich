using System.Globalization;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Admin;

/// <summary>
/// ViewModel cho một dòng/thẻ bài review chờ duyệt trong danh sách <c>/Admin/Moderation</c>.
/// </summary>
public sealed class ModerationListItemViewModel
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string AuthorName { get; init; } = string.Empty;

    public string? AuthorEmail { get; init; }

    public string RegionKey { get; init; } = string.Empty;

    public string RegionLabel { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public int? Rating { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public string? ImageUrl { get; init; }

    public string SubmittedAtVietnamText => FormatVietnamTime(CreatedAtUtc);

    internal static string FormatVietnamTime(DateTime utcTime)
    {
        var normalized = utcTime.Kind == DateTimeKind.Utc
            ? utcTime
            : DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        var vnTime = normalized.AddHours(7);
        return vnTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    public static ModerationListItemViewModel FromPlace(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);

        var regionLabel = RegionLabels.GetLabel(place.Region);
        return new ModerationListItemViewModel
        {
            Id = place.Id,
            Title = place.Name,
            AuthorName = string.IsNullOrWhiteSpace(place.AuthorName) ? "Du khách" : place.AuthorName,
            AuthorEmail = place.AuthorEmail,
            RegionKey = place.Region,
            RegionLabel = string.IsNullOrWhiteSpace(regionLabel) ? place.Region : regionLabel,
            CategoryName = place.Category?.Name ?? "Chưa phân loại",
            Rating = place.Rating,
            CreatedAtUtc = place.CreatedAt,
            ImageUrl = place.ImageUrl
        };
    }
}

/// <summary>
/// ViewModel phân trang cho màn hình danh sách bài chờ duyệt (<c>/Admin/Moderation</c>).
/// </summary>
public sealed class ModerationListViewModel
{
    public IReadOnlyList<ModerationListItemViewModel> Items { get; init; } = Array.Empty<ModerationListItemViewModel>();

    public int TotalCount { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 10;

    public int TotalPages { get; init; }

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < TotalPages;
}

/// <summary>
/// ViewModel xem chi tiết bài review khách để kiểm duyệt (<c>/Admin/Moderation/Details/{id}</c>).
/// Thuộc tính <see cref="Content"/> ánh xạ từ <see cref="Place.Description"/> để view render bằng <c>@Model.Content</c> (Razor auto-encode).
/// </summary>
public sealed class ModerationDetailViewModel
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string Content { get; init; } = string.Empty;

    public string Address { get; init; } = string.Empty;

    public string? ImageUrl { get; init; }

    public string AuthorName { get; init; } = string.Empty;

    public string? AuthorEmail { get; init; }

    public string RegionKey { get; init; } = string.Empty;

    public string RegionLabel { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public int? Rating { get; init; }

    public string ApprovalStatus { get; init; } = ApprovalStatuses.Pending;

    public bool IsPublished { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? UpdatedAtUtc { get; init; }

    public bool IsPending => string.Equals(ApprovalStatus, ApprovalStatuses.Pending, StringComparison.Ordinal);

    public bool IsApproved => string.Equals(ApprovalStatus, ApprovalStatuses.Approved, StringComparison.Ordinal);

    public bool IsRejected => string.Equals(ApprovalStatus, ApprovalStatuses.Rejected, StringComparison.Ordinal);

    public string StatusLabel => ApprovalStatus switch
    {
        ApprovalStatuses.Approved => "Đã duyệt",
        ApprovalStatuses.Rejected => "Đã từ chối",
        _ => "Chờ duyệt"
    };

    public string SubmittedAtVietnamText => ModerationListItemViewModel.FormatVietnamTime(CreatedAtUtc);

    public string? UpdatedAtVietnamText => UpdatedAtUtc.HasValue
        ? ModerationListItemViewModel.FormatVietnamTime(UpdatedAtUtc.Value)
        : null;

    public static ModerationDetailViewModel FromPlace(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);

        var regionLabel = RegionLabels.GetLabel(place.Region);
        return new ModerationDetailViewModel
        {
            Id = place.Id,
            Title = place.Name,
            Summary = place.Summary,
            Content = place.Description,
            Address = place.Address,
            ImageUrl = place.ImageUrl,
            AuthorName = string.IsNullOrWhiteSpace(place.AuthorName) ? "Du khách" : place.AuthorName,
            AuthorEmail = place.AuthorEmail,
            RegionKey = place.Region,
            RegionLabel = string.IsNullOrWhiteSpace(regionLabel) ? place.Region : regionLabel,
            CategoryName = place.Category?.Name ?? "Chưa phân loại",
            Rating = place.Rating,
            ApprovalStatus = place.ApprovalStatus,
            IsPublished = place.IsPublished,
            CreatedAtUtc = place.CreatedAt,
            UpdatedAtUtc = place.UpdatedAt
        };
    }
}

/// <summary>
/// ViewModel cho trang tổng quan Admin Dashboard (<c>/Admin/Dashboard</c>).
/// </summary>
public sealed class AdminDashboardViewModel
{
    public int PendingModerationCount { get; init; }

    public int TotalPlaceCount { get; init; }

    public int CategoryCount { get; init; }
}
