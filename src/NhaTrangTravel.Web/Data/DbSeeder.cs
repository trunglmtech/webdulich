using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.Data;

/// <summary>
/// Seeds the development database with demo Nha Trang data: sample accounts,
/// five categories and fourteen places.
/// </summary>
/// <remarks>
/// The seed is idempotent: it matches existing rows by natural keys
/// (<see cref="User.Username"/>, <see cref="Category.Slug"/>, <see cref="Place.Slug"/>),
/// so running it repeatedly never creates duplicates.
/// All passwords are hashed through <see cref="IPasswordHashService"/>; no plaintext is stored.
/// The sample credentials below are for the local study project only and are not production secrets.
/// </remarks>
public static class DbSeeder
{
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin@123";
    public const string UserUsername = "user01";
    public const string UserPassword = "User@123";
    public const string LockedUsername = "lockeduser";
    public const string LockedPassword = "Locked@123";

    public const int SampleUserCount = 3;
    public const int SampleCategoryCount = 5;
    public const int SamplePlaceCount = 14;

    /// <summary>Relative folder, under wwwroot, that holds the committed placeholder images.</summary>
    public const string SeedImageFolder = "/uploads/seed";

    private static readonly (string Username, string Password, string Email, string FullName, string Role, bool IsActive)[] SampleAccounts =
    {
        (AdminUsername, AdminPassword, "admin@nhatrang.local", "Quản trị viên", "Admin", true),
        (UserUsername, UserPassword, "user01@nhatrang.local", "Người dùng mẫu", "User", true),
        (LockedUsername, LockedPassword, "lockeduser@nhatrang.local", "Tài khoản bị khóa", "User", false)
    };

    private static readonly (string Name, string Slug, string Description, int DisplayOrder)[] SampleCategories =
    {
        ("Biển & Đảo", "bien-va-dao", "Những bãi biển, vịnh và hòn đảo nổi tiếng quanh thành phố Nha Trang.", 1),
        ("Di tích & Tâm linh", "di-tich-va-tam-linh", "Di tích lịch sử, đền tháp Chăm Pa và các ngôi chùa, nhà thờ lâu đời.", 2),
        ("Danh lam thắng cảnh", "danh-lam-thang-canh", "Núi đá, thác nước và những thắng cảnh thiên nhiên hoang sơ quanh Nha Trang.", 3),
        ("Ẩm thực & Chợ", "am-thuc-va-cho", "Chợ truyền thống, làng chài và đặc sản ẩm thực địa phương Nha Trang.", 4),
        ("Vui chơi & Giải trí", "vui-choi-va-giai-tri", "Công viên giải trí, khu vui chơi và điểm đến dành cho cả gia đình.", 5)
    };

    private static readonly SeedPlace[] SamplePlaces =
    {
        new(
            Name: "Vịnh Nha Trang",
            Slug: "vinh-nha-trang",
            CategorySlug: "bien-va-dao",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Một trong những vịnh đẹp nhất thế giới với làn nước xanh trong và hàng chục hòn đảo lớn nhỏ.",
            Description: "Vịnh Nha Trang được bình chọn là một trong những vịnh đẹp nhất hành tinh, nổi bật với làn nước trong xanh quanh năm. Vịnh rộng khoảng 507 km² với hơn 19 hòn đảo lớn nhỏ tạo nên khung cảnh hữu tình. Du khách có thể đi thuyền tham quan các đảo, lặn biển ngắm san hô hoặc ngắm vịnh từ cáp treo. Đây cũng là nơi diễn ra nhiều hoạt động thể thao dưới nước và lễ hội biển hấp dẫn.",
            Address: "Trần Phú, Lộc Thọ, Nha Trang, Khánh Hòa",
            OpeningHours: "Tham quan tự do 24/7",
            TicketPrice: "Miễn phí",
            IsFeatured: true,
            ViewCount: 4800),
        new(
            Name: "Hòn Mun",
            Slug: "hon-mun",
            CategorySlug: "bien-va-dao",
            Region: RegionLabels.NamNhaTrangKey,
            Summary: "Khu bảo tồn biển với rạn san hô đa dạng, điểm lặn biển lý tưởng nhất Nha Trang.",
            Description: "Hòn Mun là hòn đảo nằm ở phía nam vịnh Nha Trang, được chọn làm điểm lõi của Khu bảo tồn biển. Nơi đây sở hữu hệ sinh thái rạn san hô phong phú bậc nhất Việt Nam với hàng trăm loài cá và san hô. Du khách đến Hòn Mun chủ yếu để lặn biển ngắm san hô, bơi lội và tắm nắng trên bãi đá. Đảo không có dân cư sinh sống nên giữ được vẻ hoang sơ, nước biển trong vắt.",
            Address: "Vịnh Nha Trang, Nha Trang, Khánh Hòa",
            OpeningHours: "07:00 – 17:00",
            TicketPrice: "Miễn phí (phí tàu riêng)",
            IsFeatured: true,
            ViewCount: 3900),
        new(
            Name: "Bãi Dài Cam Ranh",
            Slug: "bai-dai-cam-ranh",
            CategorySlug: "bien-va-dao",
            Region: RegionLabels.NamNhaTrangKey,
            Summary: "Bãi biển hoang sơ dài 15 km với cát trắng mịn, nằm giữa Cam Ranh và Nha Trang.",
            Description: "Bãi Dài là dải cát trắng kéo dài khoảng 15 km dọc theo quốc lộ 1A, giáp ranh Nha Trang và Cam Ranh. Bãi biển còn khá hoang sơ với nước biển trong xanh và cát mịn, rất thích hợp để tắm và ngắm bình minh. Dọc bãi Dài có nhiều khu nghỉ dưỡng cao cấp và nhà hàng hải sản. Đây là điểm dừng chân lý tưởng cho du khách muốn tách khỏi sự đông đúc của trung tâm.",
            Address: "Quốc lộ 1A, Cam Hải Đông, Cam Lâm, Khánh Hòa",
            OpeningHours: "Tham quan tự do 24/7",
            TicketPrice: "Miễn phí",
            IsFeatured: false,
            ViewCount: 2200),
        new(
            Name: "Đảo Bình Ba",
            Slug: "dao-binh-ba",
            CategorySlug: "bien-va-dao",
            Region: RegionLabels.NamNhaTrangKey,
            Summary: "Hòn đảo nổi tiếng với tôm hùm và bãi biển trong xanh nằm ở vịnh Cam Ranh.",
            Description: "Đảo Bình Ba thuộc xã Cam Bình, thành phố Cam Ranh, cách Nha Trang khoảng 60 km. Đảo được biết đến là \"đảo tôm hùm\" với nghề nuôi tôm hùm lồng bè lâu đời của người dân. Du khách đến đây được thưởng thức hải sản tươi sống, tắm biển tại bãi Chướng và bãi Nồm. Phong cảnh đảo yên bình với những bãi cát nhỏ nằm dưới chân núi đá.",
            Address: "Xã Cam Bình, Cam Ranh, Khánh Hòa",
            OpeningHours: "07:00 – 18:00",
            TicketPrice: "Miễn phí (phí tàu riêng)",
            IsFeatured: false,
            ViewCount: 1700),

        new(
            Name: "Tháp Bà Ponagar",
            Slug: "thap-ba-ponagar",
            CategorySlug: "di-tich-va-tam-linh",
            Region: RegionLabels.BacNhaTrangKey,
            Summary: "Quần thể tháp Chăm Pa cổ kính thờ nữ thần Ponagar, biểu tượng văn hóa của Nha Trang.",
            Description: "Tháp Bà Ponagar là quần thể kiến trúc Chăm Pa được xây dựng từ thế kỷ 8 đến 13, thờ nữ thần Ponagar. Công trình gồm bốn ngôi tháp chính nằm trên ngọn đồi nhỏ bên bờ sông Cái. Đây là một trong những di tích Chăm Pa lớn nhất và còn nguyên vẹn nhất Việt Nam. Hằng năm vào tháng 3 âm lịch, lễ hội Tháp Bà thu hút đông đảo du khách và người dân đến dâng hương.",
            Address: "61 Hai Tháng Tư, Vĩnh Phước, Nha Trang, Khánh Hòa",
            OpeningHours: "06:00 – 18:00",
            TicketPrice: "Khoảng 30.000 VNĐ",
            IsFeatured: true,
            ViewCount: 4600),
        new(
            Name: "Nhà thờ Núi Nha Trang",
            Slug: "nha-tho-nui-nha-trang",
            CategorySlug: "di-tich-va-tam-linh",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Nhà thờ Công giáo mang kiến trúc Gothic Pháp nằm trên đồi, nhìn ra trung tâm thành phố.",
            Description: "Nhà thờ Núi (Nhà thờ Đá) được xây dựng từ năm 1928 đến 1933 theo kiến trúc Gothic của Pháp. Công trình tọa lạc trên một ngọn đồi nhỏ giữa trung tâm thành phố Nha Trang. Nhà thờ nổi bật với tháp chuông cao và những ô cửa kính màu đẹp mắt. Đây là điểm tham quan quen thuộc và cũng là nơi sinh hoạt tôn giáo của cộng đồng giáo dân địa phương.",
            Address: "01 Thái Nguyên, Phước Tân, Nha Trang, Khánh Hòa",
            OpeningHours: "07:00 – 11:00, 14:00 – 17:00 (ngoài giờ lễ)",
            TicketPrice: "Miễn phí",
            IsFeatured: false,
            ViewCount: 2500),
        new(
            Name: "Chùa Long Sơn",
            Slug: "chua-long-son",
            CategorySlug: "di-tich-va-tam-linh",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Ngôi chùa cổ nổi tiếng với tượng Phật Thích Ca ngồi trên đài sen khổng lồ trên đồi Trại Thủy.",
            Description: "Chùa Long Sơn được xây dựng từ năm 1886, là một trong những ngôi chùa lâu đời nhất Nha Trang. Chùa nằm dưới chân đồi Trại Thủy và nổi bật với tượng Kim Thân Phật Tổ cao 14 mét trên đài sen. Từ sân chùa, du khách có thể phóng tầm mắt ngắm toàn cảnh thành phố Nha Trang. Không gian chùa thanh tịnh, là điểm hành hương và tham quan tâm linh thu hút nhiều du khách.",
            Address: "22 Đường 23 tháng 10, Phương Sơn, Nha Trang, Khánh Hòa",
            OpeningHours: "06:00 – 18:00",
            TicketPrice: "Miễn phí",
            IsFeatured: true,
            ViewCount: 2800),

        new(
            Name: "Hòn Chồng",
            Slug: "hon-chong",
            CategorySlug: "danh-lam-thang-canh",
            Region: RegionLabels.BacNhaTrangKey,
            Summary: "Bãi đá granite xếp chồng kỳ lạ bên bờ biển, gắn với truyền thuyết vợ chồng.",
            Description: "Hòn Chồng là quần thể đá granite lớn xếp chồng lên nhau một cách tự nhiên bên bờ biển Nha Trang. Nơi đây gắn với truyền thuyết về người chồng ra biển đánh cá và người vợ chờ đợi hóa đá. Từ Hòn Chồng, du khách có thể ngắm toàn cảnh vịnh Nha Trang và thành phố. Khu vực còn có bãi tắm nhỏ và con đường ven biển đẹp để dạo bộ ngắm hoàng hôn.",
            Address: "Trần Phú, Vĩnh Phước, Nha Trang, Khánh Hòa",
            OpeningHours: "07:00 – 18:00",
            TicketPrice: "Khoảng 30.000 VNĐ",
            IsFeatured: true,
            ViewCount: 3300),
        new(
            Name: "Thác Yang Bay",
            Slug: "thac-yang-bay",
            CategorySlug: "danh-lam-thang-canh",
            Region: RegionLabels.TayNhaTrangKey,
            Summary: "Khu du lịch sinh thái với thác nước hùng vĩ và suối khoáng nóng giữa núi rừng.",
            Description: "Thác Yang Bay nằm trong khu du lịch sinh thái cách Nha Trang khoảng 45 km về phía tây. Thác gồm nhiều tầng nước đổ xuống từ độ cao hàng chục mét giữa rừng núi xanh tươi. Khu du lịch còn có suối khoáng nóng, hồ bơi và các hoạt động thể thao dưới nước. Đây là điểm đến phù hợp cho những ai muốn hòa mình vào thiên nhiên và thư giãn cuối tuần.",
            Address: "Xã Khánh Phú, Khánh Vĩnh, Khánh Hòa",
            OpeningHours: "07:00 – 17:00",
            TicketPrice: "Khoảng 150.000 VNĐ",
            IsFeatured: false,
            ViewCount: 1400),

        new(
            Name: "Chợ Đầm",
            Slug: "cho-dam",
            CategorySlug: "am-thuc-va-cho",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Ngôi chợ trung tâm nổi tiếng của Nha Trang, thiên đường của hải sản và đặc sản địa phương.",
            Description: "Chợ Đầm là ngôi chợ lớn và lâu đời nhất của thành phố Nha Trang, tọa lạc ngay trung tâm. Chợ bán đủ loại hải sản tươi sống, đặc sản khô và các mặt hàng thiết yếu của người dân. Đây là nơi du khách có thể mua nem chua, mực khô, yến sào và nhiều đặc sản Khánh Hòa làm quà. Khu vực ăn uống trong chợ còn phục vụ các món bún, hải sản bình dân đậm vị biển.",
            Address: "Đường 2 tháng 4, Vạn Thạnh, Nha Trang, Khánh Hòa",
            OpeningHours: "05:00 – 18:00",
            TicketPrice: "Miễn phí",
            IsFeatured: false,
            ViewCount: 2100),
        new(
            Name: "Chợ Xóm Mới",
            Slug: "cho-xom-moi",
            CategorySlug: "am-thuc-va-cho",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Khu chợ địa phương sầm uất với hàng trăm món ăn vặt và hải sản giá bình dân.",
            Description: "Chợ Xóm Mới là khu chợ đông đúc nằm trên đường Ngô Gia Tự, phục vụ chủ yếu người dân địa phương. Nơi đây nổi tiếng với các quầy ăn vặt như bánh canh chả cá, nem nướng, bánh xèo và chè. Hải sản ở chợ tươi ngon với giá phải chăng, được chế biến ngay tại chỗ theo yêu cầu. Đây là địa điểm lý tưởng để du khách khám phá ẩm thực đường phố đúng điệu Nha Trang.",
            Address: "Ngô Gia Tự, Tân Lập, Nha Trang, Khánh Hòa",
            OpeningHours: "05:00 – 21:00",
            TicketPrice: "Miễn phí",
            IsFeatured: false,
            ViewCount: 1600),
        new(
            Name: "Làng chài Nha Trang",
            Slug: "lang-chai-nha-trang",
            CategorySlug: "am-thuc-va-cho",
            Region: RegionLabels.NamNhaTrangKey,
            Summary: "Làng chài ven biển yên bình với thuyền thúng và nghề đánh bắt hải sản truyền thống.",
            Description: "Làng chài Nha Trang nằm dọc theo bờ biển phía nam thành phố, là nơi sinh sống của nhiều hộ ngư dân. Du khách đến đây có thể chiêm ngưỡng những chiếc thuyền thúng đầy màu sắc và cuộc sống lao động của người dân chài. Hải sản tươi sống được bán ngay trên bãi biển, có thể nhờ chế biến tại chỗ. Buổi sáng sớm là thời điểm tàu thuyền cập bờ nhộn nhịp nhất, mang lại trải nghiệm đời thường thú vị.",
            Address: "Ven biển phía nam, Nha Trang, Khánh Hòa",
            OpeningHours: "05:00 – 17:00",
            TicketPrice: "Miễn phí",
            IsFeatured: false,
            ViewCount: 1200),

        new(
            Name: "VinWonders Nha Trang",
            Slug: "vinwonders-nha-trang",
            CategorySlug: "vui-choi-va-giai-tri",
            Region: RegionLabels.NamNhaTrangKey,
            Summary: "Công viên giải trí lớn nhất Nha Trang trên đảo Hòn Tre với hàng trăm trò chơi và thủy cung.",
            Description: "VinWonders Nha Trang là khu vui chơi giải trí phức hợp tọa lạc trên đảo Hòn Tre, do tập đoàn Vingroup đầu tư. Công viên gồm nhiều phân khu như khu trò chơi cảm giác mạnh, thủy cung, công viên nước và vườn thú. Du khách di chuyển tới đảo bằng cáp treo vượt biển dài 3.320 mét – một trong những tuyến cáp treo dài nhất thế giới. Đây là điểm đến hấp dẫn dành cho gia đình và giới trẻ khi du lịch Nha Trang.",
            Address: "Đảo Hòn Tre, Vĩnh Nguyên, Nha Trang, Khánh Hòa",
            OpeningHours: "08:00 – 21:00",
            TicketPrice: "Từ 650.000 VNĐ",
            IsFeatured: true,
            ViewCount: 5000),
        new(
            Name: "Công viên nước Hòn Tằm",
            Slug: "cong-vien-nuoc-hon-tam",
            CategorySlug: "vui-choi-va-giai-tri",
            Region: RegionLabels.NhaTrangKey,
            Summary: "Khu du lịch sinh thái trên đảo Hòn Tằm với công viên nước và bãi biển riêng trong xanh.",
            Description: "Hòn Tằm là đảo nhỏ nằm trong vịnh Nha Trang, cách bờ khoảng 7 km, nổi tiếng với bãi biển cát trắng và nước biển trong xanh. Khu du lịch trên đảo có công viên nước với nhiều đường trượt và hồ bơi dành cho trẻ em lẫn người lớn. Du khách có thể tham gia các trò chơi dưới nước, kayak hoặc thư giãn dưới những tán dừa. Dịch vụ ăn uống và nghỉ dưỡng trên đảo khá đầy đủ, phù hợp cho kỳ nghỉ gia đình.",
            Address: "Đảo Hòn Tằm, Vĩnh Nguyên, Nha Trang, Khánh Hòa",
            OpeningHours: "07:30 – 17:00",
            TicketPrice: "Khoảng 250.000 VNĐ",
            IsFeatured: false,
            ViewCount: 2300)
    };

    /// <summary>
    /// Seeds sample accounts, categories and places if they are not present yet.
    /// Safe to call on every application start.
    /// </summary>
    public static async Task SeedAsync(ApplicationDbContext db, IPasswordHashService hasher, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(logger);

        await SeedUsersAsync(db, hasher, logger);
        await SeedCategoriesAsync(db, logger);
        // Places depend on categories and the admin account, so run last and re-read ids.
        await SeedPlacesAsync(db, logger);
    }

    /// <summary>
    /// Saves pending inserts inside a transaction and tolerates an already-satisfied insertion.
    /// If a concurrent seeder (or a pre-existing row) trips a unique constraint, the pending
    /// entries are discarded with a warning instead of crashing the caller.
    /// </summary>
    private static async Task<int> SaveAdditionsAsync(ApplicationDbContext db, ILogger logger, string group)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                // In-memory providers (used by tests) reject explicit transactions, so only
                // wrap the save in one when the provider supports it.
                var supportsTransactions = db.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";
                if (!supportsTransactions)
                {
                    return await db.SaveChangesAsync();
                }

                await using var transaction = await db.Database.BeginTransactionAsync();
                var added = await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return added;
            });
        }
        catch (DbUpdateException ex)
        {
            // A unique constraint clash means the rows were inserted elsewhere already.
            foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }

            logger.LogWarning(ex, "Seed {Group}: unique constraint clash, rows already exist; skipped.", group);
            return 0;
        }
    }

    private static async Task SeedUsersAsync(ApplicationDbContext db, IPasswordHashService hasher, ILogger logger)
    {
        var existingUsernames = new HashSet<string>(
            await db.Users.Select(u => u.Username).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);
        var existingEmails = new HashSet<string>(
            await db.Users.Select(u => u.Email).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<User>();
        foreach (var account in SampleAccounts)
        {
            // Natural keys: Username and Email are both unique indexes.
            if (existingUsernames.Contains(account.Username) || existingEmails.Contains(account.Email))
            {
                continue;
            }

            toAdd.Add(new User
            {
                Username = account.Username,
                Email = account.Email,
                PasswordHash = hasher.Hash(account.Password),
                FullName = account.FullName,
                Role = account.Role,
                IsActive = account.IsActive,
                CreatedAt = DateTime.UtcNow
            });
        }

        if (toAdd.Count == 0)
        {
            logger.LogDebug("Seed users: all {Count} sample accounts already exist.", SampleAccounts.Length);
            return;
        }

        db.Users.AddRange(toAdd);
        var added = await SaveAdditionsAsync(db, logger, "users");
        if (added > 0)
        {
            logger.LogInformation("Seed users: added {Added} sample account(s).", added);
        }
    }

    private static async Task SeedCategoriesAsync(ApplicationDbContext db, ILogger logger)
    {
        var existingSlugs = new HashSet<string>(
            await db.Categories.Select(c => c.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<Category>();
        foreach (var category in SampleCategories)
        {
            if (existingSlugs.Contains(category.Slug))
            {
                continue;
            }

            toAdd.Add(new Category
            {
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                DisplayOrder = category.DisplayOrder,
                CreatedAt = DateTime.UtcNow
            });
        }

        if (toAdd.Count == 0)
        {
            logger.LogDebug("Seed categories: all {Count} sample categories already exist.", SampleCategories.Length);
            return;
        }

        db.Categories.AddRange(toAdd);
        var added = await SaveAdditionsAsync(db, logger, "categories");
        if (added > 0)
        {
            logger.LogInformation("Seed categories: added {Added} sample category(ies).", added);
        }
    }

    private static async Task SeedPlacesAsync(ApplicationDbContext db, ILogger logger)
    {
        var categoryIds = await db.Categories
            .ToDictionaryAsync(c => c.Slug, c => c.Id, StringComparer.OrdinalIgnoreCase);

        var adminId = await db.Users
            .Where(u => u.Username == AdminUsername)
            .Select(u => u.Id)
            .FirstOrDefaultAsync();

        if (adminId == 0)
        {
            logger.LogWarning("Seed places: admin account '{Username}' not found; skipping place seed.", AdminUsername);
            return;
        }

        var existingSlugs = new HashSet<string>(
            await db.Places.Select(p => p.Slug).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        var toAdd = new List<Place>();
        foreach (var seed in SamplePlaces)
        {
            // Natural key: place Slug is a unique index.
            if (existingSlugs.Contains(seed.Slug))
            {
                continue;
            }

            if (!categoryIds.TryGetValue(seed.CategorySlug, out var categoryId))
            {
                logger.LogWarning(
                    "Seed places: category '{Slug}' missing; skipping place '{Place}'.",
                    seed.CategorySlug,
                    seed.Slug);
                continue;
            }

            toAdd.Add(new Place
            {
                Name = seed.Name,
                Slug = seed.Slug,
                Summary = seed.Summary,
                Description = seed.Description,
                Address = seed.Address,
                OpeningHours = seed.OpeningHours,
                TicketPrice = seed.TicketPrice,
                ImageUrl = $"{SeedImageFolder}/{seed.Slug}.png",
                IsFeatured = seed.IsFeatured,
                IsPublished = true,
                ViewCount = seed.ViewCount,
                Region = seed.Region,
                OwnerType = OwnerTypes.Admin,
                ApprovalStatus = ApprovalStatuses.Approved,
                DonationTotal = 0m,
                CategoryId = categoryId,
                CreatedByUserId = adminId,
                CreatedAt = DateTime.UtcNow
            });
        }

        if (toAdd.Count > 0)
        {
            db.Places.AddRange(toAdd);
            var added = await SaveAdditionsAsync(db, logger, "places");
            if (added > 0)
            {
                logger.LogInformation("Seed places: added {Added} sample place(s).", added);
            }
        }
        else
        {
            logger.LogDebug("Seed places: all {Count} sample places already exist.", SamplePlaces.Length);
        }

        // Backfill cho DB cũ: nếu bản ghi mẫu đã tồn tại từ trước khi có cột Region nên còn ở giá trị mặc định
        // "nha-trang", đồng bộ lại đúng khu vực theo bảng ánh xạ SamplePlaces (không ghi đè bản ghi đã gán khu vực khác).
        var expectedRegionBySlug = SamplePlaces
            .Where(s => !string.Equals(s.Region, RegionLabels.NhaTrangKey, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(s => s.Slug, s => s.Region, StringComparer.OrdinalIgnoreCase);

        var legacyPlaces = await db.Places
            .Where(p => p.Region == RegionLabels.NhaTrangKey && expectedRegionBySlug.Keys.Contains(p.Slug))
            .ToListAsync();

        if (legacyPlaces.Count > 0)
        {
            foreach (var place in legacyPlaces)
            {
                place.Region = expectedRegionBySlug[place.Slug];
            }

            await db.SaveChangesAsync();
            logger.LogInformation("Seed places: synced Region for {Count} legacy sample place(s).", legacyPlaces.Count);
        }
    }

    private sealed record SeedPlace(
        string Name,
        string Slug,
        string CategorySlug,
        string Region,
        string Summary,
        string Description,
        string Address,
        string OpeningHours,
        string TicketPrice,
        bool IsFeatured,
        int ViewCount);
}
