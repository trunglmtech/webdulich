using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class PlaceFactoryTests
{
    [Fact]
    public void CreateTouristReview_EnforcesInv4PendingUnpublishedDefaults()
    {
        var review = Place.CreateTouristReview(
            name: "Trải nghiệm lặn biển Hòn Mun",
            slug: "trai-nghiem-lan-bien-hon-mun",
            summary: "Nước trong, san hô đẹp",
            description: "Nội dung review chi tiết của khách du lịch.",
            address: "Hòn Mun, Nha Trang",
            authorName: "Nguyễn Văn A",
            authorEmail: "vana@example.com",
            rating: 5,
            region: RegionType.NamNhaTrang,
            categoryId: 1,
            createdByUserId: 1);

        Assert.Equal(OwnerTypes.Tourist, review.OwnerType);
        Assert.Equal(ApprovalStatuses.Pending, review.ApprovalStatus);
        Assert.False(review.IsPublished);
        Assert.False(review.IsFeatured);
        Assert.Equal(0m, review.DonationTotal);
        Assert.Null(review.BoostUntil);
        Assert.Equal(RegionLabels.NamNhaTrangKey, review.Region);
        Assert.Equal(5, review.Rating);
        Assert.Equal("Nguyễn Văn A", review.AuthorName);
        Assert.Equal("vana@example.com", review.AuthorEmail);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    public void CreateTouristReview_InvalidRating_ThrowsArgumentOutOfRange(int invalidRating)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Place.CreateTouristReview(
                name: "Review lỗi sao",
                slug: "review-loi-sao",
                summary: "Tóm tắt",
                description: "Mô tả",
                address: "Nha Trang",
                authorName: "Khách",
                authorEmail: null,
                rating: invalidRating,
                region: RegionType.NhaTrang,
                categoryId: 1,
                createdByUserId: 1));
    }

    [Fact]
    public void CreateAdminPlace_EnforcesInv1AdminApprovedDefaults()
    {
        var place = Place.CreateAdminPlace(
            name: "Tháp Bà Ponagar",
            slug: "thap-ba-ponagar",
            summary: "Di tích Chăm Pa",
            description: "Mô tả chi tiết",
            address: "61 Hai Tháng Tư, Vĩnh Phước, Nha Trang",
            region: RegionType.BacNhaTrang,
            categoryId: 2,
            createdByUserId: 1);

        Assert.Equal(OwnerTypes.Admin, place.OwnerType);
        Assert.Equal(ApprovalStatuses.Approved, place.ApprovalStatus);
        Assert.True(place.IsPublished);
        Assert.False(place.IsFeatured);
        Assert.Equal(0m, place.DonationTotal);
        Assert.Null(place.BoostUntil);
        Assert.Equal(RegionLabels.BacNhaTrangKey, place.Region);
    }
}
