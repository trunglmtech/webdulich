using System.Collections.ObjectModel;

namespace NhaTrangTravel.Web.Models;

/// <summary>
/// Một mức ủng hộ (donate) cố định để đẩy bài review du khách lên vị trí HOT.
/// </summary>
public sealed record DonationTier(
    int AmountVnd,
    int Days,
    string AmountLabel,
    string Label,
    string Description);

/// <summary>
/// Bảng mức tiền ủng hộ cố định (allowlist phía server).
/// Client chỉ được chọn mức tiền; số ngày đẩy bài luôn do server ánh xạ, tuyệt đối không nhận từ client.
/// </summary>
public static class DonationTiers
{
    public static IReadOnlyList<DonationTier> All { get; } = new ReadOnlyCollection<DonationTier>(
        new[]
        {
            new DonationTier(
                AmountVnd: 30_000,
                Days: 7,
                AmountLabel: "30.000 đ",
                Label: "30.000 đ — Đẩy HOT 7 ngày",
                Description: "Hiển thị huy hiệu HOT và ưu tiên đầu trang trong 7 ngày."),
            new DonationTier(
                AmountVnd: 50_000,
                Days: 15,
                AmountLabel: "50.000 đ",
                Label: "50.000 đ — Đẩy HOT 15 ngày",
                Description: "Lựa chọn phổ biến để bài review nổi bật suốt 15 ngày."),
            new DonationTier(
                AmountVnd: 100_000,
                Days: 30,
                AmountLabel: "100.000 đ",
                Label: "100.000 đ — Đẩy HOT 30 ngày",
                Description: "Giữ vị trí ưu tiên trên trang chủ và danh sách tròn 1 tháng."),
            new DonationTier(
                AmountVnd: 200_000,
                Days: 60,
                AmountLabel: "200.000 đ",
                Label: "200.000 đ — Đẩy HOT 60 ngày",
                Description: "Hỗ trợ tối đa, đẩy bài review nổi bật liên tục trong 60 ngày.")
        });

    private static readonly IReadOnlyDictionary<int, DonationTier> ByAmount =
        All.ToDictionary(t => t.AmountVnd);

    public static bool IsValidAmount(int amountVnd) => ByAmount.ContainsKey(amountVnd);

    public static bool TryGetTier(int amountVnd, out DonationTier tier) =>
        ByAmount.TryGetValue(amountVnd, out tier!);

    public static bool TryGetDays(int amountVnd, out int days)
    {
        if (ByAmount.TryGetValue(amountVnd, out var tier))
        {
            days = tier.Days;
            return true;
        }

        days = 0;
        return false;
    }

    public static int GetDays(int amountVnd)
    {
        if (ByAmount.TryGetValue(amountVnd, out var tier))
        {
            return tier.Days;
        }

        throw new ArgumentException(
            $"Mức tiền ủng hộ {amountVnd:N0} VNĐ không hợp lệ. Chỉ chấp nhận 30.000, 50.000, 100.000 hoặc 200.000 VNĐ.",
            nameof(amountVnd));
    }

    public static string GetLabel(int amountVnd)
    {
        if (ByAmount.TryGetValue(amountVnd, out var tier))
        {
            return tier.Label;
        }

        throw new ArgumentException(
            $"Mức tiền ủng hộ {amountVnd:N0} VNĐ không hợp lệ.",
            nameof(amountVnd));
    }
}
