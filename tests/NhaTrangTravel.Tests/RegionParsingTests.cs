using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class RegionParsingTests
{
    [Theory]
    [InlineData("nha-trang", RegionType.NhaTrang)]
    [InlineData("bac-nha-trang", RegionType.BacNhaTrang)]
    [InlineData("nam-nha-trang", RegionType.NamNhaTrang)]
    [InlineData("tay-nha-trang", RegionType.TayNhaTrang)]
    public void TryParse_ValidLowercaseKeys_ReturnsTrueAndMatchingEnum(string key, RegionType expected)
    {
        var parsed = RegionLabels.TryParse(key, out var actual);

        Assert.True(parsed);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("NHA-TRANG", RegionType.NhaTrang)]
    [InlineData("Bac-Nha-Trang", RegionType.BacNhaTrang)]
    [InlineData("  nam-nha-trang  ", RegionType.NamNhaTrang)]
    [InlineData("tAy-NhA-tRaNg", RegionType.TayNhaTrang)]
    public void TryParse_CaseInsensitiveAndTrimmedKeys_ReturnsTrue(string key, RegionType expected)
    {
        var parsed = RegionLabels.TryParse(key, out var actual);

        Assert.True(parsed);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("dong-nha-trang")]
    [InlineData("Nha Trang")]
    [InlineData("cam-ranh")]
    [InlineData("nha_trang")]
    public void TryParse_InvalidOrEmptyKeys_ReturnsFalse(string? key)
    {
        var parsed = RegionLabels.TryParse(key, out _);

        Assert.False(parsed);
    }

    [Theory]
    [InlineData(RegionType.NhaTrang, "nha-trang", "Nha Trang")]
    [InlineData(RegionType.BacNhaTrang, "bac-nha-trang", "Bắc Nha Trang")]
    [InlineData(RegionType.NamNhaTrang, "nam-nha-trang", "Nam Nha Trang")]
    [InlineData(RegionType.TayNhaTrang, "tay-nha-trang", "Tây Nha Trang")]
    public void BidirectionalMapping_RoundTripsEnumKeyAndVietnameseLabel(
        RegionType region,
        string expectedKey,
        string expectedLabel)
    {
        var key = RegionLabels.ToKey(region);
        Assert.Equal(expectedKey, key);

        Assert.True(RegionLabels.TryParse(key, out var roundTripped));
        Assert.Equal(region, roundTripped);

        Assert.Equal(expectedLabel, RegionLabels.GetLabel(region));
        Assert.Equal(expectedLabel, RegionLabels.GetLabel(key));
        Assert.Equal(expectedLabel, RegionLabels.GetLabel(key.ToUpperInvariant()));
    }

    [Fact]
    public void TryNormalize_ValidAndInvalidInputs_ReturnsExpectedResult()
    {
        Assert.True(RegionLabels.TryNormalize("  BAC-NHA-TRANG ", out var normalized));
        Assert.Equal("bac-nha-trang", normalized);

        Assert.False(RegionLabels.TryNormalize("khong-ton-tai", out var invalidNormalized));
        Assert.Null(invalidNormalized);

        Assert.False(RegionLabels.TryNormalize(null, out var nullNormalized));
        Assert.Null(nullNormalized);
    }

    [Fact]
    public void AllRegions_ContainsExactlyFourRegionsInOrder()
    {
        Assert.Equal(4, RegionLabels.All.Count);
        Assert.Equal(
            new[] { "nha-trang", "bac-nha-trang", "nam-nha-trang", "tay-nha-trang" },
            RegionLabels.All.Select(r => r.Key).ToArray());
    }

    [Fact]
    public void StatusConstants_MatchDatabaseSchemaValues()
    {
        Assert.Equal("admin", OwnerTypes.Admin);
        Assert.Equal("tourist", OwnerTypes.Tourist);
        Assert.Equal("pending", ApprovalStatuses.Pending);
        Assert.Equal("approved", ApprovalStatuses.Approved);
        Assert.Equal("rejected", ApprovalStatuses.Rejected);
    }
}
