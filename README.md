# Website Giới thiệu Du lịch Nha Trang

Ứng dụng web giới thiệu các địa điểm du lịch nổi bật tại Nha Trang (Khánh Hòa) kèm hệ thống quản trị nội dung, xây dựng bằng ASP.NET Core 8 MVC, Entity Framework Core 8 và Microsoft SQL Server.

## Giới thiệu

**NhaTrangTravel** giải quyết bài toán tra cứu tập trung các điểm đến du lịch tại Nha Trang (biển đảo, di tích, danh lam thắng cảnh, ẩm thực, khu vui chơi) đồng thời cung cấp trang quản trị giúp quản lý danh mục và nội dung địa điểm thuận tiện, an toàn.

- **Khách du lịch (Công khai)**: duyệt địa điểm nổi bật, lọc theo danh mục, tìm kiếm theo từ khóa tiếng Việt, xem thông tin chi tiết (địa chỉ, giờ mở cửa, giá vé tham khảo, địa điểm cùng loại) trên cả máy tính và điện thoại.
- **Quản trị viên (Admin)**: đăng nhập vào khu vực `/Admin`, theo dõi thống kê tổng quan và thực hiện thêm, sửa, xóa danh mục cùng địa điểm du lịch kèm tải ảnh minh họa.

## Tính năng

### Khu vực công khai
- Trang chủ giới thiệu du lịch Nha Trang, ưu tiên hiển thị các bài đang được đẩy (**HOT**) và các địa điểm nổi bật.
- Danh sách địa điểm hỗ trợ lọc theo danh mục (`Categories`), lọc theo khu vực và phân trang.
- Trang chi tiết địa điểm hiển thị hình ảnh, mô tả, địa chỉ, giờ mở cửa, giá vé tham khảo, lượt xem và các địa điểm liên quan.
- Tìm kiếm theo từ khóa tiếng Việt kết hợp bộ lọc danh mục và khu vực; hiển thị trạng thái rỗng thân thiện khi không có kết quả.
- Giao diện responsive xây dựng trên Bootstrap 5, tương thích từ màn hình điện thoại (`375px`) đến máy tính (`1440px`).

### Bài viết cộng đồng (`Articles`)
- **Khách đăng bài viết giới thiệu khu vực**: khách truy cập (không bắt buộc đăng nhập) có thể đăng bài viết giới thiệu trải nghiệm theo 4 khu vực kèm ảnh minh họa tùy chọn; bài mới luôn vào trạng thái chờ duyệt (`Status = 'pending'`) và chỉ hiển thị công khai sau khi quản trị viên duyệt (`Status = 'approved'`).
- **Ủng hộ (donate) đẩy bài viết HOT**: khách có thể gửi yêu cầu ủng hộ bài viết theo 4 mức mô phỏng (`30.000đ` = 7 ngày, `50.000đ` = 15 ngày, `100.000đ` = 30 ngày, `200.000đ` = 60 ngày); khi quản trị viên xác nhận đã nhận tiền, bài viết được cộng dồn tổng ủng hộ, gắn nhãn **HOT** và đẩy lên đầu trang chủ trong thời hạn tương ứng.

### Đánh giá địa điểm (`Reviews`)
- **Người dùng đã đăng nhập đánh giá trực tiếp**: thành viên đã đăng nhập gửi điểm sao (`1–5`) và nhận xét ngay trên trang chi tiết địa điểm; đánh giá **hiển thị ngay không qua duyệt**.
- **Mỗi người 1 đánh giá / địa điểm**: gửi lại sẽ cập nhật đánh giá cũ; người dùng được sửa hoặc xóa đánh giá của chính mình; trang chi tiết tự động hiển thị điểm trung bình (`AVG(Rating)`) và danh sách đánh giá mới nhất trước.

### Khu vực
- Phân loại toàn bộ địa điểm và bài viết theo **4 khu vực**: **Nha Trang** (trung tâm), **Bắc Nha Trang**, **Nam Nha Trang** và **Tây Nha Trang**.
- Hỗ trợ lọc danh sách theo khu vực (tự fallback về tất cả khi tham số không hợp lệ).

### Khu vực quản trị (`/Admin`)
- Đăng nhập, đăng ký tài khoản thường và đăng xuất.
- Trang tổng quan (`Dashboard`) thống kê số lượng địa điểm, danh mục, người dùng và lượt xem.
- Quản lý danh mục địa điểm (`Categories`): xem danh sách, thêm, sửa và xóa (chặn xóa khi còn địa điểm tham chiếu).
- Quản lý địa điểm du lịch (`Places`): xem, tìm kiếm, thêm, sửa, xóa kèm chọn khu vực và tải lên hình ảnh đại diện.
- Duyệt hoặc từ chối **bài viết cộng đồng do khách gửi (`Articles`)** và xác nhận yêu cầu ủng hộ đẩy bài.

### Bảo mật
- **Băm mật khẩu**: sử dụng BCrypt (`BCrypt.Net-Next`) với work factor `12`, giới hạn mật khẩu theo chuẩn 72 byte UTF-8.
- **Xác thực Cookie**: Cookie `NhaTrangTravel.Auth` cấu hình `HttpOnly`, `SameSite=Lax`, trượt hạn phiên 2 giờ, tự động áp dụng `Secure` ngoài môi trường phát triển và xác thực lại trạng thái `IsActive` trong CSDL ở mỗi yêu cầu.
- **Chống CSRF**: kích hoạt kiểm tra Anti-Forgery Token toàn cục (`AutoValidateAntiforgeryTokenAttribute`) cho mọi phương thức không an toàn (`POST`, `PUT`, `PATCH`, `DELETE`).
- **Phân quyền theo vai trò**: toàn bộ khu vực quản trị kế thừa `AdminBaseController` với `[Authorize(Roles = "Admin")]`; người chưa đăng nhập chuyển hướng `/Account/Login` (HTTP 302), tài khoản thường bị từ chối truy cập với HTTP 403 (`/Account/AccessDenied`).
- **Chống tấn công brute-force**: khóa tạm tài khoản 15 phút sau 5 lần đăng nhập sai liên tiếp (`LoginThrottle`) kết hợp giới hạn tốc độ 10 yêu cầu/phút/IP cho các endpoint xác thực (HTTP 429).
- **Bảo vệ tải tệp & đầu vào**: kiểm tra định dạng phần mở rộng, MIME type, magic bytes và dung lượng tối đa 5 MB khi tải ảnh; kiểm tra `Url.IsLocalUrl` chống Open Redirect; áp dụng security headers (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`).

## Công nghệ sử dụng

| Thành phần | Công nghệ / Thư viện |
|---|---|
| Nền tảng & Web Framework | ASP.NET Core 8 MVC (`.NET 8 LTS`) |
| ORM & Migration | Entity Framework Core 8 (`8.0.11`, Code-First) |
| Cơ sở dữ liệu | Microsoft SQL Server (Express / LocalDB) |
| Giao diện | Razor Views + Bootstrap 5 |
| Băm mật khẩu | `BCrypt.Net-Next` (`4.2.0`) |
| Kiểm thử tự động | xUnit (`2.9.2`), `Microsoft.AspNetCore.Mvc.Testing`, EF Core InMemory |

## Kiến trúc & cấu trúc thư mục

Ứng dụng tổ chức theo kiến trúc MVC phân tách rõ tầng điều phối (`Controllers`), giao diện (`Views`), thực thể (`Models`), dữ liệu biểu mẫu (`ViewModels`), nghiệp vụ (`Services`) và truy cập dữ liệu (`Data`).

```text
webdulich/
├── docs/                                   # Tài liệu phân tích, thiết kế, kế hoạch và kiểm thử
│   ├── 01-phan-tich-yeu-cau.md
│   ├── 02-thiet-ke-csdl.md
│   ├── 03-thiet-ke-kien-truc-mvc.md
│   ├── 04-use-case.md
│   ├── 05-ke-hoach-8-tuan.md
│   ├── 06-ke-hoach-kiem-thu.md
│   └── 07-quy-trinh-lam-viec-va-review.md
├── src/
│   └── NhaTrangTravel.Web/                 # Ứng dụng ASP.NET Core 8 MVC
│       ├── Areas/Admin/                    # Khu vực quản trị (Controllers, Views, _AdminLayout)
│       ├── Controllers/                    # HomeController, AccountController
│       ├── Data/                           # ApplicationDbContext, Migrations, DbSeeder
│       ├── Infrastructure/                 # Tiện ích khởi chạy (SeedData opt-in)
│       ├── Models/                         # Thực thể miền: User, Category, Place
│       ├── Properties/                     # launchSettings.json (hồ sơ chạy http/https)
│       ├── Services/                       # AuthService, BcryptPasswordHashService, LoginThrottle, CookieEvents
│       ├── ViewModels/                     # Dữ liệu truyền vào View/Form (Auth/LoginViewModel, RegisterViewModel)
│       ├── Views/                          # Razor Views công khai (Home, Account, Shared/_Layout)
│       ├── wwwroot/                        # Tài nguyên tĩnh (css, js, lib Bootstrap, uploads/seed)
│       ├── appsettings.json                # Cấu hình mặc định và chuỗi kết nối SQL Server
│       ├── appsettings.Development.example.json
│       ├── NhaTrangTravel.Web.csproj
│       └── Program.cs                      # Cấu hình DI, Authentication, RateLimiter, Middleware
├── tests/
│   └── NhaTrangTravel.Tests/               # Bộ kiểm thử đơn vị và tích hợp (xUnit)
├── Directory.Build.props
├── NhaTrangTravel.sln
└── README.md
```

Vai trò từng thư mục chính trong `src/NhaTrangTravel.Web/`:
- **Controllers/**: tiếp nhận HTTP request khu vực công khai và xác thực, gọi dịch vụ nghiệp vụ và trả về View hoặc chuyển hướng.
- **Views/**: giao diện Razor (`.cshtml`) dùng chung `_Layout.cshtml` cho khách truy cập và các màn hình tài khoản.
- **Models/**: ánh xạ 5 bảng cơ sở dữ liệu (**3 bảng lõi** `User`, `Category`, `Place` + **2 bảng mở rộng** `Article`, `Review`).
- **ViewModels/**: tách biệt dữ liệu biểu mẫu và validation khỏi thực thể CSDL để chống overposting.
- **Services/**: đóng gói nghiệp vụ xác thực, băm mật khẩu BCrypt, chống brute-force và sự kiện kiểm tra Cookie.
- **Data/**: cấu hình Fluent API (`ApplicationDbContext`), EF Core Migrations và `DbSeeder`.
- **Areas/Admin/**: phân vùng quản trị độc lập gồm `AdminBaseController`, `DashboardController` và bố cục `_AdminLayout.cshtml`.
- **wwwroot/**: chứa stylesheet, script, thư viện Bootstrap 5 và ảnh minh họa dữ liệu mẫu (`uploads/seed/`).

## Mô hình dữ liệu

Cơ sở dữ liệu SQL Server (`NhaTrangTravelDb`) áp dụng mô hình **5 bảng = 3 bảng lõi + 2 bảng mở rộng** (giữ nguyên 3 bảng lõi theo yêu cầu CLO2 và tách riêng 2 bảng mở rộng để không trộn khái niệm địa điểm chính thức, bài viết cộng đồng và đánh giá địa điểm):

- **3 bảng lõi**:
  - **`Users`**: lưu tài khoản người dùng (`Username`, `Email`, `PasswordHash`, `FullName`, `Role`, `IsActive`, `CreatedAt`, `UpdatedAt`), ràng buộc `UNIQUE` trên `Username`/`Email` và `CHECK` vai trò chỉ nhận `Admin` hoặc `User`.
  - **`Categories`**: lưu danh mục loại hình du lịch (`Name`, `Slug`, `Description`, `DisplayOrder`), ràng buộc `UNIQUE` trên `Name` và `Slug`.
  - **`Places`**: lưu địa điểm du lịch chính thức do Admin quản lý (`Name`, `Slug`, `Summary`, `Description`, `Address`, `ImageUrl`, `OpeningHours`, `TicketPrice`, `Region`, `IsFeatured`, `IsPublished`, `ViewCount`, `CategoryId`, `CreatedByUserId`).
- **2 bảng mở rộng**:
  - **`Articles`**: lưu bài viết giới thiệu khu vực do khách đăng (`Title`, `Slug`, `Summary`, `Content`, `ImageUrl`, `Region`, `CategoryId`, `AuthorUserId`, `AuthorName`, `AuthorEmail`, `Status`, `IsFeatured`, `DonationTotal`, `BoostUntil`, `ViewCount`).
  - **`Reviews`**: lưu đánh giá địa điểm của người dùng đã đăng nhập (`PlaceId`, `UserId`, `Rating` 1–5, `Comment`, ràng buộc duy nhất `UQ_Reviews_Place_User`).

Toàn bộ cột lưu nội dung tiếng Việt dùng kiểu `NVARCHAR`. Xem sơ đồ ERD và đặc tả chi tiết từng cột tại [docs/02-thiet-ke-csdl.md](docs/02-thiet-ke-csdl.md).

## Yêu cầu hệ thống

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) trở lên
- Microsoft SQL Server Express (`.\SQLEXPRESS`) hoặc SQL Server LocalDB (`(localdb)\mssqllocaldb`)
- Công cụ dòng lệnh Entity Framework Core (`dotnet-ef`)

## Cài đặt và chạy

### 1. Tải mã nguồn và khôi phục gói phụ thuộc

```bash
git clone https://github.com/trunglmtech/webdulich.git
cd webdulich
dotnet restore
```

### 2. Cài đặt công cụ `dotnet-ef` (nếu máy chưa có)

```bash
dotnet tool install --global dotnet-ef
```

### 3. Cấu hình chuỗi kết nối SQL Server

Tệp `src/NhaTrangTravel.Web/appsettings.json` đang cấu hình sẵn chuỗi kết nối mặc định trỏ tới SQL Server Express:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=.\\SQLEXPRESS;Database=NhaTrangTravelDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
}
```

Nếu dùng **SQL Server LocalDB** hoặc instance khác, cập nhật `ConnectionStrings:DefaultConnection` trong `appsettings.json` (ví dụ `Server=(localdb)\\mssqllocaldb;...`) hoặc ghi đè cục bộ qua `appsettings.Development.json` / `dotnet user-secrets`.

### 4. Tạo cơ sở dữ liệu bằng EF Core Migration

```bash
dotnet ef database update -p src/NhaTrangTravel.Web -s src/NhaTrangTravel.Web
```

### 5. Bật nạp dữ liệu mẫu (tùy chọn cho môi trường phát triển)

Mặc định cờ `SeedData:Enabled` là `false` để tránh tự động ghi dữ liệu khi chạy kiểm thử hoặc triển khai. Để nạp dữ liệu mẫu (3 tài khoản, 5 danh mục, 14 địa điểm Nha Trang) khi khởi chạy, chọn một trong hai cách sau:

- **Cách 1 (khuyến nghị)** — sao chép tệp mẫu thành `appsettings.Development.json` (tệp này đã có trong `.gitignore` và đặt sẵn `"SeedData": { "Enabled": true }`):

```bash
cp src/NhaTrangTravel.Web/appsettings.Development.example.json src/NhaTrangTravel.Web/appsettings.Development.json
```

*(Trên Windows PowerShell có thể dùng `Copy-Item src/NhaTrangTravel.Web/appsettings.Development.example.json src/NhaTrangTravel.Web/appsettings.Development.json`.)*

- **Cách 2** — cấu hình qua `dotnet user-secrets`:

```bash
dotnet user-secrets init --project src/NhaTrangTravel.Web
dotnet user-secrets set "SeedData:Enabled" "true" --project src/NhaTrangTravel.Web
```

### 6. Khởi chạy ứng dụng

```bash
dotnet run --project src/NhaTrangTravel.Web
```

Hoặc khởi chạy với hồ sơ HTTPS:

```bash
dotnet run --project src/NhaTrangTravel.Web --launch-profile https
```

### URL truy cập

- Hồ sơ mặc định (`http`): `http://localhost:5148`
- Hồ sơ `https`: `https://localhost:7248` (và `http://localhost:5148`)
- Đăng nhập: `/Account/Login`
- Trang quản trị: `/Admin/Dashboard`

## Tài khoản mẫu

Các tài khoản dưới đây được khởi tạo tự động bởi `src/NhaTrangTravel.Web/Data/DbSeeder.cs` khi bật `SeedData:Enabled = true` (kèm 5 danh mục và 14 địa điểm du lịch Nha Trang; cơ chế nạp dữ liệu có tính idempotent, chạy lại không tạo bản ghi trùng):

| Tên đăng nhập | Mật khẩu | Email | Vai trò | Trạng thái | Mục đích |
|---|---|---|---|---|---|
| `admin` | `Admin@123` | `admin@nhatrang.local` | `Admin` | Hoạt động | Truy cập và quản trị khu vực `/Admin` |
| `user01` | `User@123` | `user01@nhatrang.local` | `User` | Hoạt động | Kiểm thử người dùng thường (bị chặn HTTP 403 khi vào `/Admin`) |
| `lockeduser` | `Locked@123` | `lockeduser@nhatrang.local` | `User` | Bị khóa (`IsActive = false`) | Kiểm thử từ chối đăng nhập tài khoản bị vô hiệu hóa |

> **Lưu ý**: Các tài khoản trên **chỉ dùng cho môi trường phát triển cục bộ**, không sử dụng trên môi trường sản xuất.

## Kiểm thử

Chạy toàn bộ bộ kiểm thử tự động:

```bash
dotnet test
```

Hiện tại dự án có **257 bài kiểm thử tự động** trong `tests/NhaTrangTravel.Tests` (bao gồm kiểm thử đơn vị và kiểm thử tích hợp cho xác thực, phân quyền, quản trị, tìm kiếm/lọc và mô hình dữ liệu). Một số nhóm nền tảng tiêu biểu:

| Nhóm kiểm thử | Số lượng | Phạm vi kiểm chứng |
|---|---|---|
| `AuthIntegrationTests` | 16 | Phân quyền `/Admin` (302/403), đăng nhập/đăng xuất, cờ Cookie, CSRF (400), Open Redirect, SQLi, Overposting, rate limit (429), brute-force lockout và vô hiệu hóa phiên |
| `AuthServiceTests` | 15 | Xác thực tài khoản, đăng ký, kiểm tra trùng username/email, độ dài mật khẩu và khóa tạm |
| `BcryptPasswordHashServiceTests` | 11 | Băm và xác minh BCrypt, salt ngẫu nhiên và giới hạn 72 byte UTF-8 |
| `DbSeederTests` | 7 | Nạp 3 tài khoản, 5 danh mục, 14 địa điểm và tính idempotent |
| `LoginThrottleTests` | 5 | Đếm lần sai, khóa 15 phút và hết hạn khóa |
| `DbContextModelTests` | 3 | Cấu trúc 3 bảng, khóa ngoại, chỉ mục và ràng buộc SQL Server |
| `SeedingStartupTests` | 2 | Cơ chế opt-in `SeedData:Enabled` và khởi động an toàn khi CSDL chưa sẵn sàng |
| `SmokeTests` | 1 | Khởi chạy trang chủ và HTTP security headers |

Kịch bản kiểm thử thủ công chi tiết (46 test case) xem tại [docs/06-ke-hoach-kiem-thu.md](docs/06-ke-hoach-kiem-thu.md).

## Tài liệu

| STT | Tài liệu | Mô tả |
|---|---|---|
| 1 | [docs/01-phan-tich-yeu-cau.md](docs/01-phan-tich-yeu-cau.md) | Phân tích yêu cầu chức năng (`FR-01`..`FR-20`), phi chức năng (`NFR-01`..`NFR-12`), tác nhân và ma trận truy vết |
| 2 | [docs/02-thiet-ke-csdl.md](docs/02-thiet-ke-csdl.md) | Thiết kế cơ sở dữ liệu 5 bảng SQL Server (3 bảng lõi + `Articles`, `Reviews`), ràng buộc và sơ đồ ERD |
| 3 | [docs/03-thiet-ke-kien-truc-mvc.md](docs/03-thiet-ke-kien-truc-mvc.md) | Kiến trúc ASP.NET Core MVC, `ArticleService`, `ReviewService`, luồng request, xác thực và bảo mật |
| 4 | [docs/04-use-case.md](docs/04-use-case.md) | Sơ đồ tổng quát và đặc tả chi tiết 18 Use Case (`UC-01` đến `UC-18`) |
| 5 | [docs/05-ke-hoach-8-tuan.md](docs/05-ke-hoach-8-tuan.md) | Lộ trình triển khai 8 tuần, danh sách đầu việc, nhánh Git và tiêu chí kiểm thử |
| 6 | [docs/06-ke-hoach-kiem-thu.md](docs/06-ke-hoach-kiem-thu.md) | Chiến lược kiểm thử và 46 kịch bản kiểm thử Positive, Negative và Security (`TC-01`..`TC-46`) |
| 7 | [docs/07-quy-trinh-lam-viec-va-review.md](docs/07-quy-trinh-lam-viec-va-review.md) | Quy trình Git/GitHub, chuẩn Conventional Commits tiếng Việt và checklist review PR |

## Tác giả

- **Lê Minh Trung** — `0602trungle95@gmail.com` — GitHub: [@trunglmtech](https://github.com/trunglmtech)
