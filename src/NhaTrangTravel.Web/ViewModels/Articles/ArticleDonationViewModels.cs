using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.ViewModels.Articles;

/// <summary>
/// ViewModel cho trang chọn mức ủng hộ bài viết (<c>GET/POST /bai-viet/{slug}/ung-ho</c>).
/// Chống overposting: form chỉ bind <see cref="AmountVnd"/> và <see cref="DonorName"/>;
/// số ngày đẩy bài luôn ánh xạ phía server từ <see cref="DonationTiers"/>.
/// </summary>
public sealed class ArticleDonateFormViewModel
{
    [Required(ErrorMessage = "Vui lòng chọn một mức tiền ủng hộ.")]
    [Display(Name = "Mức tiền ủng hộ")]
    public int? AmountVnd { get; set; }

    [StringLength(100, ErrorMessage = "Tên người ủng hộ không được vượt quá 100 ký tự.")]
    [Display(Name = "Tên người ủng hộ (không bắt buộc)")]
    public string? DonorName { get; set; }

    // Thông tin hiển thị ngữ cảnh bài viết (do Controller nạp từ ArticleService, không tin từ client)
    public int ArticleId { get; set; }

    public string ArticleTitle { get; set; } = string.Empty;

    public string ArticleSlug { get; set; } = string.Empty;

    public string RegionLabel { get; set; } = string.Empty;

    public string? CategoryName { get; set; }

    public string AuthorName { get; set; } = string.Empty;

    public decimal DonationTotal { get; set; }

    public bool IsHot { get; set; }

    public string? BoostUntilVietnamText { get; set; }

    public IReadOnlyList<DonationTier> Tiers { get; set; } = DonationTiers.All;
}

/// <summary>
/// ViewModel cho trang hướng dẫn chuyển khoản mô phỏng (<c>GET /bai-viet/{slug}/ung-ho/huong-dan?ref=...</c>).
/// </summary>
public sealed class ArticleDonateGuideViewModel
{
    public const string DemoBankName = "Ngân hàng Thương mại Cổ phần Biển Xanh (DEMO)";
    public const string DemoAccountNumber = "0000 1234 5678 (Tài khoản giả lập)";
    public const string DemoAccountHolder = "NHA TRANG TRAVEL DEMO";

    public int ArticleId { get; init; }

    public string ArticleTitle { get; init; } = string.Empty;

    public string ArticleSlug { get; init; } = string.Empty;

    public int AmountVnd { get; init; }

    public string AmountLabel { get; init; } = string.Empty;

    public int Days { get; init; }

    public string? DonorName { get; init; }

    public string ReferenceCode { get; init; } = string.Empty;

    public DateTime CreatedAtUtc { get; init; }

    public string CreatedAtVietnamText => FormatVietnamTime(CreatedAtUtc);

    public string BankName => DemoBankName;

    public string AccountNumber => DemoAccountNumber;

    public string AccountHolder => DemoAccountHolder;

    public static ArticleDonateGuideViewModel FromRequest(DonationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var amountLabel = DonationTiers.TryGetTier(request.AmountVnd, out var tier)
            ? tier.AmountLabel
            : $"{request.AmountVnd:N0} đ";

        return new ArticleDonateGuideViewModel
        {
            ArticleId = request.ArticleId,
            ArticleTitle = request.ArticleTitle,
            ArticleSlug = request.ArticleSlug,
            AmountVnd = request.AmountVnd,
            AmountLabel = amountLabel,
            Days = request.Days,
            DonorName = request.DonorName,
            ReferenceCode = request.ReferenceCode,
            CreatedAtUtc = request.CreatedAtUtc
        };
    }

    internal static string FormatVietnamTime(DateTime utcTime)
    {
        var normalized = utcTime.Kind == DateTimeKind.Utc
            ? utcTime
            : DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return normalized.AddHours(7).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    internal static string FormatVietnamDate(DateTime utcTime)
    {
        var normalized = utcTime.Kind == DateTimeKind.Utc
            ? utcTime
            : DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return normalized.AddHours(7).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }
}
