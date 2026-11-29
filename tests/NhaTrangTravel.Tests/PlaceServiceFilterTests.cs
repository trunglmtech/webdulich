using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class PlaceServiceFilterTests
{
    [Fact]
    public async Task GetPagedAsync_FiltersByValidRegion_CaseInsensitive()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Chợ Đầm", "cho-dam", region: RegionLabels.NhaTrangKey),
            PlaceTestDbHelper.CreatePlace(culture.Id, admin.Id, "Hòn Chồng", "hon-chong", region: RegionLabels.BacNhaTrangKey),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Hòn Mun", "hon-mun", region: RegionLabels.NamNhaTrangKey),
            PlaceTestDbHelper.CreatePlace(culture.Id, admin.Id, "Thác Yang Bay", "thac-yang-bay", region: RegionLabels.TayNhaTrangKey));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var north = await service.GetPagedAsync(new PlaceQuery { Region = "  BAC-NHA-TRANG " }, CancellationToken.None);
        Assert.Single(north.Items);
        Assert.Equal("hon-chong", north.Items[0].Slug);

        var west = await service.GetPagedAsync(new PlaceQuery { Region = RegionLabels.TayNhaTrangKey }, CancellationToken.None);
        Assert.Single(west.Items);
        Assert.Equal("thac-yang-bay", west.Items[0].Slug);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("dong-nha-trang")]
    [InlineData("invalid-region")]
    public async Task GetPagedAsync_InvalidRegion_IgnoresFilterAndReturnsAll(string? rawRegion)
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Chợ Đầm", "cho-dam", region: RegionLabels.NhaTrangKey),
            PlaceTestDbHelper.CreatePlace(culture.Id, admin.Id, "Hòn Chồng", "hon-chong", region: RegionLabels.BacNhaTrangKey),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Thác Yang Bay", "thac-yang-bay", region: RegionLabels.TayNhaTrangKey));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(new PlaceQuery { Region = rawRegion }, CancellationToken.None);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(3, result.Items.Count);
    }

    [Fact]
    public async Task GetPagedAsync_FiltersByCategoryId()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Hòn Mun", "hon-mun"),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Bãi Dài", "bai-dai"),
            PlaceTestDbHelper.CreatePlace(culture.Id, admin.Id, "Tháp Bà Ponagar", "thap-ba-ponagar"));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(new PlaceQuery { CategoryId = culture.Id }, CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal("thap-ba-ponagar", result.Items[0].Slug);
    }

    [Fact]
    public async Task GetPagedAsync_KeywordSearchesNameSummaryAndDescription_AndReturnsEmptyOnMismatch()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(
                culture.Id,
                admin.Id,
                name: "Tháp Bà Ponagar",
                slug: "thap-ba-ponagar",
                summary: "Kiến trúc Chăm Pa cổ kính",
                description: "Nằm bên bờ sông Cái"),
            PlaceTestDbHelper.CreatePlace(
                beach.Id,
                admin.Id,
                name: "Hòn Mun",
                slug: "hon-mun",
                summary: "Khu bảo tồn rạn san hô đẹp",
                description: "Lặn biển ngắm cá nhiệt đới"));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var byName = await service.GetPagedAsync(new PlaceQuery { Keyword = "  ponagar  " }, CancellationToken.None);
        Assert.Single(byName.Items);
        Assert.Equal("thap-ba-ponagar", byName.Items[0].Slug);

        var bySummary = await service.GetPagedAsync(new PlaceQuery { Keyword = "san hô" }, CancellationToken.None);
        Assert.Single(bySummary.Items);
        Assert.Equal("hon-mun", bySummary.Items[0].Slug);

        var byDescription = await service.GetPagedAsync(new PlaceQuery { Keyword = "sông Cái" }, CancellationToken.None);
        Assert.Single(byDescription.Items);
        Assert.Equal("thap-ba-ponagar", byDescription.Items[0].Slug);

        var noMatch = await service.GetPagedAsync(new PlaceQuery { Keyword = "Đà Lạt" }, CancellationToken.None);
        Assert.Empty(noMatch.Items);
        Assert.Equal(0, noMatch.TotalCount);
    }

    [Fact]
    public async Task GetPagedAsync_KeywordWithSqlLikeWildcards_TreatsCharactersLiterally()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Giảm 50% vé", "giam-50-phan-tram"),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Hòn Mun", "hon-mun"));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(new PlaceQuery { Keyword = "50%" }, CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal("giam-50-phan-tram", result.Items[0].Slug);
    }
}
