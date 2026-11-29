using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class PlaceServicePagingTests
{
    [Fact]
    public async Task GetPagedAsync_ReturnsCorrectPagesAndMetadata()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var baseTime = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        for (var i = 1; i <= 11; i++)
        {
            db.Places.Add(PlaceTestDbHelper.CreatePlace(
                beach.Id,
                admin.Id,
                name: $"Địa điểm {i:D2}",
                slug: $"dia-diem-{i:D2}",
                createdAt: baseTime.AddMinutes(i)));
        }

        await db.SaveChangesAsync();
        var service = new PlaceService(db, new FixedTimeProvider(baseTime.AddHours(1)));

        var page1 = await service.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 5 }, CancellationToken.None);
        Assert.Equal(11, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.Equal(1, page1.Page);
        Assert.Equal(5, page1.PageSize);
        Assert.False(page1.HasPrevious);
        Assert.True(page1.HasNext);
        Assert.Equal(5, page1.Items.Count);
        Assert.Equal("Địa điểm 11", page1.Items[0].Name);

        var page2 = await service.GetPagedAsync(new PlaceQuery { Page = 2, PageSize = 5 }, CancellationToken.None);
        Assert.Equal(5, page2.Items.Count);
        Assert.True(page2.HasPrevious);
        Assert.True(page2.HasNext);
        Assert.Equal("Địa điểm 06", page2.Items[0].Name);

        var page3 = await service.GetPagedAsync(new PlaceQuery { Page = 3, PageSize = 5 }, CancellationToken.None);
        Assert.Single(page3.Items);
        Assert.True(page3.HasPrevious);
        Assert.False(page3.HasNext);
        Assert.Equal("Địa điểm 01", page3.Items[0].Name);
    }

    [Fact]
    public async Task GetPagedAsync_PageSizeExceedingMaximum_ClampsTo48()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var baseTime = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

        for (var i = 1; i <= 55; i++)
        {
            db.Places.Add(PlaceTestDbHelper.CreatePlace(
                beach.Id,
                admin.Id,
                name: $"Place {i:D2}",
                slug: $"place-{i:D2}",
                createdAt: baseTime.AddMinutes(i)));
        }

        await db.SaveChangesAsync();
        var service = new PlaceService(db, new FixedTimeProvider(baseTime.AddHours(2)));

        var result = await service.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 200 }, CancellationToken.None);

        Assert.Equal(PlaceQuery.MaxPageSize, result.PageSize);
        Assert.Equal(48, result.Items.Count);
        Assert.Equal(55, result.TotalCount);
        Assert.Equal(2, result.TotalPages);
        Assert.True(result.HasNext);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-3, -5, 1, 1)]
    [InlineData(1, 1000, 1, PlaceQuery.MaxPageSize)]
    public async Task GetPagedAsync_BoundaryPageAndPageSize_ClampsSafely(
        int inputPage,
        int inputPageSize,
        int expectedPage,
        int expectedPageSize)
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        for (var i = 1; i <= 5; i++)
        {
            db.Places.Add(PlaceTestDbHelper.CreatePlace(
                beach.Id,
                admin.Id,
                name: $"Điểm {i}",
                slug: $"diem-{i}"));
        }

        await db.SaveChangesAsync();
        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(
            new PlaceQuery { Page = inputPage, PageSize = inputPageSize },
            CancellationToken.None);

        Assert.Equal(expectedPage, result.Page);
        Assert.Equal(expectedPageSize, result.PageSize);
        Assert.Equal(Math.Min(expectedPageSize, 5), result.Items.Count);
        Assert.Equal(5, result.TotalCount);
    }

    [Fact]
    public async Task GetPagedAsync_MaxIntPage_DoesNotOverflowAndReturnsEmptyWithAccurateTotalCount()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        for (var i = 1; i <= 3; i++)
        {
            db.Places.Add(PlaceTestDbHelper.CreatePlace(
                beach.Id,
                admin.Id,
                name: $"Điểm {i}",
                slug: $"diem-{i}"));
        }

        await db.SaveChangesAsync();
        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(
            new PlaceQuery { Page = int.MaxValue, PageSize = PlaceQuery.MaxPageSize },
            CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.True(result.HasPrevious);
        Assert.False(result.HasNext);
    }
}
