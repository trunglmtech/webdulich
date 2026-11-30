using System.Globalization;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Admin;

/// <summary>
/// Một yêu cầu ủng hộ đang chờ xác nhận trong <c>/Admin/Donation</c>.
/// </summary>
public sealed class AdminDonationItemViewModel
{
    public Guid Id { get; init; }

    public string ReferenceCode { get; init; } = string.Empty;

    public int ArticleId { get; init; }

    public string ArticleTitle { get; init; } = string.Empty;

    public string ArticleSlug { get; init; } = string.Empty;

    public int AmountVnd { get; init; }

    public string AmountLabel { get; init; } = string.Empty;

    public int Days { get; init; }

    public string DonorDisplayName { get; init; } = "Ẩn danh";

    public DateTime CreatedAtUtc { get; init; }

    public string CreatedAtVietnamText => FormatVietnamTime(CreatedAtUtc);

    internal static string FormatVietnamTime(DateTime utcTime)
    {
        var normalized = utcTime.Kind == DateTimeKind.Utc
            ? utcTime
            : DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return normalized.AddHours(7).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    public static AdminDonationItemViewModel FromRequest(DonationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var amountLabel = DonationTiers.TryGetTier(request.AmountVnd, out var tier)
            ? tier.AmountLabel
            : $"{request.AmountVnd:N0} đ";

        return new AdminDonationItemViewModel
        {
            Id = request.Id,
            ReferenceCode = request.ReferenceCode,
            ArticleId = request.ArticleId,
            ArticleTitle = request.ArticleTitle,
            ArticleSlug = request.ArticleSlug,
            AmountVnd = request.AmountVnd,
            AmountLabel = amountLabel,
            Days = request.Days,
            DonorDisplayName = string.IsNullOrWhiteSpace(request.DonorName) ? "Ẩn danh" : request.DonorName,
            CreatedAtUtc = request.CreatedAtUtc
        };
    }
}

/// <summary>
/// ViewModel danh sách yêu cầu ủng hộ chờ xác nhận cho trang <c>/Admin/Donation</c>.
/// </summary>
public sealed class AdminDonationListViewModel
{
    public IReadOnlyList<AdminDonationItemViewModel> Items { get; init; } = Array.Empty<AdminDonationItemViewModel>();

    public int TotalCount => Items.Count;
}
