using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class DonationTiersTests
{
    [Fact]
    public void All_ContainsExactlyFourExpectedTiersInAscendingOrder()
    {
        var tiers = DonationTiers.All;

        Assert.Equal(4, tiers.Count);
        Assert.Equal(
            new[] { (30_000, 7), (50_000, 15), (100_000, 30), (200_000, 60) },
            tiers.Select(t => (t.AmountVnd, t.Days)).ToArray());

        Assert.All(tiers, tier =>
        {
            Assert.False(string.IsNullOrWhiteSpace(tier.AmountLabel));
            Assert.False(string.IsNullOrWhiteSpace(tier.Label));
            Assert.False(string.IsNullOrWhiteSpace(tier.Description));
        });
    }

    [Theory]
    [InlineData(30_000, 7)]
    [InlineData(50_000, 15)]
    [InlineData(100_000, 30)]
    [InlineData(200_000, 60)]
    public void GetDaysAndTryGetTier_ValidAmounts_ReturnExpectedDays(int amountVnd, int expectedDays)
    {
        Assert.True(DonationTiers.IsValidAmount(amountVnd));
        Assert.Equal(expectedDays, DonationTiers.GetDays(amountVnd));

        var foundDays = DonationTiers.TryGetDays(amountVnd, out var days);
        Assert.True(foundDays);
        Assert.Equal(expectedDays, days);

        var foundTier = DonationTiers.TryGetTier(amountVnd, out var tier);
        Assert.True(foundTier);
        Assert.Equal(amountVnd, tier.AmountVnd);
        Assert.Equal(expectedDays, tier.Days);
    }

    [Theory]
    [InlineData(-50_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(29_999)]
    [InlineData(40_000)]
    [InlineData(75_000)]
    [InlineData(150_000)]
    [InlineData(500_000)]
    public void GetDays_InvalidAmount_ThrowsArgumentException(int invalidAmount)
    {
        Assert.False(DonationTiers.IsValidAmount(invalidAmount));
        Assert.False(DonationTiers.TryGetDays(invalidAmount, out _));
        Assert.False(DonationTiers.TryGetTier(invalidAmount, out _));
        Assert.Throws<ArgumentException>(() => DonationTiers.GetDays(invalidAmount));
    }
}
