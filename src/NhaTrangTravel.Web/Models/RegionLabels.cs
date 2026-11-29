using System.Diagnostics.CodeAnalysis;

namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Ánh xạ hai chiều giữa <see cref="RegionType"/>, khóa ASCII lưu CSDL và nhãn hiển thị tiếng Việt.
/// </summary>
public static class RegionLabels
{
    public const string NhaTrangKey = "nha-trang";
    public const string BacNhaTrangKey = "bac-nha-trang";
    public const string NamNhaTrangKey = "nam-nha-trang";
    public const string TayNhaTrangKey = "tay-nha-trang";

    public sealed record RegionOption(RegionType Region, string Key, string Label);

    public static IReadOnlyList<RegionOption> All { get; } =
    [
        new(RegionType.NhaTrang, NhaTrangKey, "Nha Trang"),
        new(RegionType.BacNhaTrang, BacNhaTrangKey, "Bắc Nha Trang"),
        new(RegionType.NamNhaTrang, NamNhaTrangKey, "Nam Nha Trang"),
        new(RegionType.TayNhaTrang, TayNhaTrangKey, "Tây Nha Trang")
    ];

    private static readonly Dictionary<string, RegionOption> ByKey = All
        .ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<RegionType, RegionOption> ByEnum = All
        .ToDictionary(item => item.Region);

    /// <summary>
    /// Chuyển <see cref="RegionType"/> sang khóa ASCII lưu trong CSDL.
    /// </summary>
    public static string ToKey(RegionType region)
    {
        if (ByEnum.TryGetValue(region, out var option))
        {
            return option.Key;
        }

        throw new ArgumentOutOfRangeException(nameof(region), region, "Giá trị RegionType không hợp lệ.");
    }

    /// <summary>
    /// Parse khóa khu vực (không phân biệt hoa thường, tự cắt khoảng trắng) sang <see cref="RegionType"/>.
    /// Trả về <c>false</c> khi đầu vào null, rỗng hoặc không khớp 4 khu vực hợp lệ để caller fallback về "tất cả".
    /// </summary>
    public static bool TryParse(string? key, out RegionType region)
    {
        if (!string.IsNullOrWhiteSpace(key) && ByKey.TryGetValue(key.Trim(), out var option))
        {
            region = option.Region;
            return true;
        }

        region = default;
        return false;
    }

    /// <summary>
    /// Chuẩn hóa chuỗi khu vực về khóa ASCII viết thường hợp lệ; trả về <c>false</c> nếu không hợp lệ.
    /// </summary>
    public static bool TryNormalize(string? rawRegion, [NotNullWhen(true)] out string? normalizedKey)
    {
        if (TryParse(rawRegion, out var region))
        {
            normalizedKey = ToKey(region);
            return true;
        }

        normalizedKey = null;
        return false;
    }

    /// <summary>
    /// Lấy nhãn hiển thị tiếng Việt có dấu từ <see cref="RegionType"/>.
    /// </summary>
    public static string GetLabel(RegionType region)
    {
        if (ByEnum.TryGetValue(region, out var option))
        {
            return option.Label;
        }

        throw new ArgumentOutOfRangeException(nameof(region), region, "Giá trị RegionType không hợp lệ.");
    }

    /// <summary>
    /// Lấy nhãn hiển thị tiếng Việt có dấu từ khóa ASCII; trả về chuỗi rỗng nếu khóa không hợp lệ.
    /// </summary>
    public static string GetLabel(string? key) =>
        TryParse(key, out var region) ? GetLabel(region) : string.Empty;
}
