# 03. Thiết Kế Kiến Trúc ASP.NET MVC, Phân Quyền & Bảo Mật

Tài liệu trình bày kiến trúc tổng thể theo mô hình **ASP.NET Core 8.0 MVC**, danh sách Model / ViewModel / View / Controller / Service dự kiến, luồng xử lý HTTP Request, chiến lược xác thực – phân quyền và các lớp bảo mật trọng tâm phục vụ CLO1, CLO2, CLO3 và phản biện CLO4.

---

## 1. Kiến trúc tổng thể ASP.NET MVC

Ứng dụng áp dụng kiến trúc phân lớp gọn nhẹ xoay quanh mô hình **MVC (Model – View – Controller)** kết hợp lớp **Service** và **Entity Framework Core**:

```mermaid
flowchart LR
    Client["Trình duyệt (Mobile / Desktop)"] -->|HTTP/HTTPS Request| MW["ASP.NET Core Middleware Pipeline\n(HTTPS, StaticFiles, Routing,\nAuthentication, Authorization)"]
    MW --> Ctrl["Controller\n(Public Controllers & Admin Area)"]
    Ctrl -->|Gọi nghiệp vụ| Svc["Services Layer\n(PlaceService, CategoryService,\nAuthService, FileUploadService)"]
    Svc -->|EF Core LINQ| DbCtx["Data Layer\n(ApplicationDbContext)"]
    DbCtx -->|SQL Parameterized| SQL[("SQL Server\nUsers | Categories | Places")]
    Svc -->|Trả DTO / ViewModel| Ctrl
    Ctrl -->|Bind ViewModel| View["Razor Views (.cshtml)\n(Bootstrap 5 Responsive)"]
    View -->|HTML Response| Client
```

### Vai trò từng thành phần trong mô hình MVC
- **Model (`Models/Entities` & `Models/ViewModels`)**:
  - *Entities* (`User`, `Category`, `Place`): Ánh xạ trực tiếp tới 3 bảng SQL Server qua EF Core.
  - *ViewModels*: Chứa dữ liệu truyền giữa Controller và View kèm DataAnnotations validation (`[Required]`, `[StringLength]`, `[EmailAddress]`) — tách biệt khỏi Entity để chống lỗ hổng **Mass Assignment / Overposting**.
- **View (`Views/` & `Areas/Admin/Views/`)**:
  - Sử dụng Razor (`.cshtml`) và Bootstrap 5, chia layout rõ ràng: `_Layout.cshtml` (giao diện du khách) và `_AdminLayout.cshtml` (giao diện quản trị).
  - Dùng Tag Helpers (`asp-controller`, `asp-action`, `asp-for`, `asp-validation-for`) để tự động chèn Anti-Forgery Token và hiển thị lỗi validation.
- **Controller (`Controllers/` & `Areas/Admin/Controllers/`)**:
  - Tiếp nhận request, kiểm tra `ModelState.IsValid`, gọi Service xử lý nghiệp vụ, trả về View, Redirect hoặc mã lỗi HTTP (`404`, `403`, `400`). Không viết trực tiếp logic hash mật khẩu hay xử lý file phức tạp trong Controller.

---

## 2. Danh sách Model, ViewModel, Controller, View và Service dự kiến

### 2.1. Entities & ViewModels

| Nhóm | Lớp dự kiến | Vai trò |
|---|---|---|
| **Entities** (`Models/Entities/`) | `User`, `Category`, `Place` | Ánh xạ 3 bảng CSDL SQL Server |
| **Public ViewModels** (`Models/ViewModels/`) | `HomeIndexViewModel`, `PlaceListViewModel`, `PlaceDetailViewModel`, `PagedResult<T>` | Hiển thị trang chủ, danh sách phân trang/tìm kiếm, chi tiết địa điểm |
| **Auth ViewModels** (`Models/ViewModels/Account/`) | `LoginViewModel`, `RegisterViewModel` | Validate đăng nhập, đăng ký (không chứa trường `Role`) |
| **Admin ViewModels** (`Models/ViewModels/Admin/`) | `DashboardViewModel`, `CategoryFormViewModel`, `PlaceFormViewModel`, `AdminPlaceListItemViewModel` | Validate form thêm/sửa danh mục & địa điểm kèm `IFormFile? ImageFile` |

### 2.2. Controllers & Route dự kiến

| Khu vực | Controller | Route chính | Phân quyền |
|---|---|---|---|
| **Public** | `HomeController` | `/`, `/Home/Index`, `/Home/Error` | `[AllowAnonymous]` |
| **Public** | `PlacesController` | `/Places` (danh sách + tìm kiếm/lọc), `/Places/Details/{id}` (hoặc `/dia-diem/{slug}`) | `[AllowAnonymous]` |
| **Account** | `AccountController` | `/Account/Login` (GET/POST), `/Account/Register` (GET/POST), `/Account/Logout` (POST), `/Account/AccessDenied` (GET) | `Login`/`Register`/`AccessDenied`: Public; `Logout`: `[Authorize]` |
| **Admin Area** | `AdminBaseController` (base) | Tiền tố `/Admin/...` | `[Area("Admin")]` + `[Authorize(Roles = "Admin")]` |
| **Admin Area** | `DashboardController` | `/Admin` hoặc `/Admin/Dashboard` | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `CategoriesController` | `/Admin/Categories` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `PlacesController` | `/Admin/Places` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | Kế thừa `AdminBaseController` (`Admin` only) |

### 2.3. Views dự kiến

| Thư mục View | Các file Razor chính | Mục đích |
|---|---|---|
| `Views/Shared/` | `_Layout.cshtml`, `_ValidationScriptsPartial.cshtml`, `_Pagination.cshtml`, `_ToastAlert.cshtml`, `Error.cshtml`, `NotFound.cshtml` | Khung chung responsive, thanh điều hướng, phân trang, thông báo |
| `Views/Home/` | `Index.cshtml` | Hero banner Nha Trang, danh mục nổi bật, top địa điểm nổi bật |
| `Views/Places/` | `Index.cshtml`, `Details.cshtml` | Tìm kiếm/lọc + danh sách phân trang; trang chi tiết địa điểm & gợi ý liên quan |
| `Views/Account/` | `Login.cshtml`, `Register.cshtml`, `AccessDenied.cshtml` | Form đăng nhập/đăng ký và trang thông báo từ chối quyền (403) |
| `Areas/Admin/Views/Shared/` | `_AdminLayout.cshtml` | Layout sidebar quản trị (responsive offcanvas trên mobile) |
| `Areas/Admin/Views/Dashboard/` | `Index.cshtml` | Thẻ thống kê tổng quan & bảng địa điểm mới nhất |
| `Areas/Admin/Views/Categories/` | `Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml` | Quản trị danh mục loại địa điểm |
| `Areas/Admin/Views/Places/` | `Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml` | Quản trị địa điểm du lịch kèm preview ảnh |

### 2.4. Services dự kiến (`Services/`)

| Service | Trách nhiệm chính |
|---|---|
| `IPasswordHashService` / `BcryptPasswordHashService` | Băm mật khẩu (`HashPassword`) và kiểm tra (`VerifyPassword`) bằng `BCrypt.Net-Next` |
| `IAuthService` / `AuthService` | Xác thực thông tin đăng nhập, kiểm tra `IsActive`, tạo danh sách `Claim`, xử lý đăng ký kiểm tra trùng lặp |
| `IFileUploadService` / `LocalFileUploadService` | Kiểm tra extension, MIME type, magic bytes, giới hạn 5MB; sinh tên file GUID; lưu & xóa ảnh trong `wwwroot/uploads/places/` |
| `ISlugService` / `VietnameseSlugService` | Chuyển tên địa điểm/danh mục tiếng Việt có dấu sang `slug` không dấu duy nhất |
| `IPlaceService` / `PlaceService` | Truy vấn công khai (phân trang, tìm kiếm, lọc), tăng `ViewCount`, CRUD địa điểm cho Admin |
| `ICategoryService` / `CategoryService` | Truy vấn danh mục, CRUD danh mục kèm kiểm tra ràng buộc trước khi xóa |

---

## 3. Luồng xử lý Request chi tiết

### 3.1. Luồng truy cập trang quản trị `/Admin/Places/Create` (Phân quyền)

```mermaid
sequenceDiagram
    actor User as Trình duyệt
    participant MW as Auth & Authorization Middleware
    participant Ctrl as Admin PlacesController
    participant Svc as PlaceService & FileUploadService
    participant DB as SQL Server

    User->>MW: GET /Admin/Places/Create (kèm Auth Cookie nếu có)
    alt Chưa có Cookie hợp lệ
        MW-->>User: HTTP 302 Redirect -> /Account/Login?ReturnUrl=/Admin/Places/Create
    else Đã đăng nhập nhưng Role = "User"
        MW-->>User: HTTP 403 -> /Account/AccessDenied
    else Đã đăng nhập với Role = "Admin"
        MW->>Ctrl: Cho phép vào Action Create()
        Ctrl-->>User: Trả về View Create.cshtml (kèm Anti-Forgery Token)
        User->>MW: POST /Admin/Places/Create (Form + Ảnh + __RequestVerificationToken)
        MW->>Ctrl: Kiểm tra Role=Admin & ValidateAntiForgeryToken
        Ctrl->>Ctrl: Kiểm tra ModelState.IsValid
        Ctrl->>Svc: Validate ảnh & lưu vào wwwroot/uploads/places/
        Svc->>DB: INSERT INTO Places (Parameterized SQL)
        DB-->>Svc: OK (PlaceId)
        Svc-->>Ctrl: Thành công
        Ctrl-->>User: HTTP 302 Redirect -> /Admin/Places (TempData thông báo thành công)
    end
```

---

## 4. Chiến lược xác thực & phân quyền (Authentication & Authorization)

### 4.1. Lưu phiên đăng nhập: Cookie Authentication (chọn chính)

Thay vì tự lưu `UserId`/`Role` vào `HttpContext.Session` (dễ mất phiên khi restart app và khó tích hợp với `[Authorize(Roles = "Admin")]`), dự án sử dụng cơ chế chuẩn **ASP.NET Core Cookie Authentication** (`Microsoft.AspNetCore.Authentication.Cookies`):

- **Cơ chế hoạt động**: Khi đăng nhập thành công, `AccountController` tạo `ClaimsPrincipal` chứa:
  - `ClaimTypes.NameIdentifier`: `user.Id.ToString()`
  - `ClaimTypes.Name`: `user.Username`
  - `ClaimTypes.Email`: `user.Email`
  - `ClaimTypes.GivenName`: `user.FullName`
  - `ClaimTypes.Role`: `user.Role` (`"Admin"` hoặc `"User"`)
- **Mã hóa & chống giả mạo**: Ticket được ký và mã hóa tự động bởi ASP.NET Core **Data Protection API** trước khi gửi xuống trình duyệt; người dùng không thể sửa `Role` trong cookie.
- **Thuộc tính Cookie bảo mật**:
  - `Cookie.Name = "NhaTrangTravel.Auth"`
  - `Cookie.HttpOnly = true` (JavaScript không đọc được cookie, giảm thiểu rủi ro đánh cắp phiên qua XSS)
  - `Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest` ở dev / `Always` ở production HTTPS
  - `Cookie.SameSite = SameSiteMode.Lax` (tăng cường chống CSRF)
  - `ExpireTimeSpan = TimeSpan.FromHours(2)` với `SlidingExpiration = true`
  - `LoginPath = "/Account/Login"`
  - `AccessDeniedPath = "/Account/AccessDenied"`

### 4.2. Phân quyền theo vai trò (`Role-Based Access Control`)
- Mọi Controller trong `Areas/Admin/Controllers/` đều kế thừa `AdminBaseController` được gắn:
  ```csharp
  [Area("Admin")]
  [Authorize(Roles = "Admin")]
  public abstract class AdminBaseController : Controller { }
  ```
- Nhờ đặt ở lớp cha `AdminBaseController`, tránh được rủi ro quên gắn `[Authorize]` khi thêm Controller quản trị mới.
- Ngoài ra, ở `Views/Shared/_Layout.cshtml`, liên kết tới trang quản trị chỉ hiển thị khi `User.IsInRole("Admin")`, nhưng **bảo vệ thật sự luôn nằm ở phía server** (`[Authorize(Roles = "Admin")]`).

### 4.3. So sánh & Lựa chọn thuật toán Hash mật khẩu: **BCrypt** vs PBKDF2

| Tiêu chí | **BCrypt (`BCrypt.Net-Next`)** *(Lựa chọn chính)* | **PBKDF2 (`PasswordHasher<T>` / Rfc2898)** *(Phương án thay thế)* |
|---|---|---|
| Cơ chế bảo mật | Blowfish-based, tự sinh salt ngẫu nhiên 128-bit, work factor điều chỉnh được (chọn `12`) | HMAC-SHA256/SHA512 lặp nhiều vòng (100.000+ iterations) kèm salt |
| Độ gọn nhẹ với CSDL 3 bảng | Rất gọn: không cần cài ASP.NET Core Identity (tránh phát sinh thêm 7 bảng) | Dùng được `PasswordHasher<User>` độc lập nhưng thường đi kèm gói Identity |
| Định dạng chuỗi hash | Chuỗi chuẩn 60 ký tự (`$2a$12$...` hoặc `$2b$12$...`) dễ nhận diện khi kiểm tra SQL Server lúc bảo vệ | Chuỗi Base64 chứa version + salt + subkey |
| Chống tấn công GPU | Kháng GPU tốt hơn PBKDF2 nhờ yêu cầu bộ nhớ nội bộ của thuật toán Blowfish | Dễ bị tăng tốc trên GPU hơn BCrypt nếu số vòng thấp |

- **Quyết định**: Chọn **BCrypt (`BCrypt.Net-Next`, work factor = 12)**. Khi bảo vệ đồ án (CLO4), sinh viên chỉ cần mở bảng `Users` trong SQL Server để chứng minh `PasswordHash` có dạng `$2a$12$...` khác hoàn toàn nhau kể cả khi 2 tài khoản đặt cùng mật khẩu (nhờ random salt).

---

## 5. Các biện pháp bảo mật trọng yếu

| Nguy cơ bảo mật | Biện pháp phòng chống áp dụng trong dự án |
|---|---|
| **CSRF (Cross-Site Request Forgery)** | Kích hoạt `[AutoValidateAntiforgeryToken]` toàn cục (hoặc `[ValidateAntiForgeryToken]` trên mọi action `POST` gồm Login, Register, Logout, Create, Edit, Delete). Mọi form Razor sử dụng Tag Helper `<form method="post">` tự sinh input ẩn `__RequestVerificationToken`. |
| **XSS (Cross-Site Scripting)** | Razor View tự động HTML-encode mọi biểu thức `@Model.Name`, `@Model.Description`. Quy định **cấm dùng `@Html.Raw(...)`** với dữ liệu nhập từ form. Thiết lập response headers `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`. |
| **SQL Injection** | 100% truy vấn sử dụng **EF Core LINQ** (sinh SQL tham số hóa `@p0`, `@p1`). Cấm tuyệt đối ghép chuỗi SQL (`FromSqlRaw($"... {keyword}")`). |
| **Upload ảnh độc hại & Path Traversal** | `LocalFileUploadService` thực hiện đủ 5 bước: (1) Kiểm tra dung lượng `<= 5 MB` (`5 * 1024 * 1024` bytes); (2) Kiểm tra whitelist phần mở rộng `.jpg`, `.jpeg`, `.png`, `.webp`; (3) Kiểm tra MIME `ContentType`; (4) Đọc **magic bytes** đầu tệp (JPEG `FF D8 FF`, PNG `89 50 4E 47`, WebP `52 49 46 46 ... 57 45 42 50`) để chặn file đổi đuôi giả mạo; (5) Bỏ hoàn toàn tên file gốc của người dùng, lưu bằng `Guid.NewGuid() + ext` vào `wwwroot/uploads/places/`. |
| **Open Redirect** | Trong `AccountController.Login`, chỉ chuyển hướng về `returnUrl` khi `!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)`; ngược lại chuyển về `/` hoặc `/Admin`. |
| **Mass Assignment / Overposting** | Mọi action `POST` nhận **ViewModel** chuyên biệt thay vì Entity `User` hay `Place`; `RegisterViewModel` không có thuộc tính `Role` (luôn gán cứng `Role = "User"` ở server). |
| **Lộ thông tin lỗi hệ thống** | Không hiển thị Stack Trace ở môi trường Production (`UseExceptionHandler("/Home/Error")`). Thông báo đăng nhập sai dùng thông điệp chung: *"Tên đăng nhập hoặc mật khẩu không đúng"* (tránh lộ username tồn tại hay không). |

---

## 5A. Chống brute-force, khóa tài khoản, ghi log & kiểm tra magic bytes (bổ sung sau review)

### 5A.1. Rate limiting & chống brute-force đăng nhập (NFR-09)
- **Tầng 1 – ASP.NET Core RateLimiter** (`Microsoft.AspNetCore.RateLimiting`, có sẵn trong .NET 8): policy `"login"` dạng *fixed window* **10 request / phút / IP** gắn bằng `[EnableRateLimiting("login")]` trên `POST /Account/Login` và `POST /Account/Register`; vượt ngưỡng trả HTTP `429 Too Many Requests`.
- **Tầng 2 – Đếm số lần sai theo tài khoản**: `LoginAttemptService` dùng `IMemoryCache` (key `login-fail:{username}`) để đếm lần sai. **Sai 5 lần liên tiếp → khóa tạm 15 phút**; thành công thì reset bộ đếm. Thông báo vẫn dùng câu chung để không lộ tài khoản tồn tại hay không.
- Lý do dùng bộ nhớ đệm thay vì thêm cột/bảng: giữ đúng **3 bảng** theo CLO2; khi khởi động lại ứng dụng bộ đếm reset — chấp nhận được cho phạm vi đồ án.

### 5A.2. Cơ chế lockout tài khoản
| Loại khóa | Cơ chế | Ai mở khóa |
|---|---|---|
| **Khóa tạm (tự động)** | 5 lần sai trong `LoginAttemptService` → từ chối đăng nhập 15 phút kể cả khi đúng mật khẩu | Tự hết hạn sau 15 phút |
| **Khóa vĩnh viễn (thủ công)** | Cột `Users.IsActive = 0` — `AuthService` từ chối đăng nhập; middleware kiểm tra lại `IsActive` khi validate cookie (`OnValidatePrincipal`) để đá phiên đang mở | Admin đặt lại `IsActive = 1` (qua SQL/seed trong phạm vi đồ án) |

### 5A.3. Logging (`ILogger<T>`)
| Sự kiện | Mức log | Nội dung ghi (không bao giờ ghi mật khẩu/token) |
|---|---|---|
| Đăng nhập thất bại | `Warning` | Username đã nhập, IP, thời điểm, số lần sai hiện tại |
| Khóa tạm tài khoản / vượt rate limit | `Warning` | Username, IP, thời điểm hết khóa |
| Đăng nhập thành công / đăng xuất | `Information` | UserId, Role, IP |
| Truy cập bị từ chối 403 | `Warning` | UserId, Role, đường dẫn bị chặn |
| Thao tác Admin nhạy cảm (tạo/sửa/xóa Place, Category) | `Information` | AdminId, hành động, Id bản ghi, tên bản ghi |
| Upload ảnh bị từ chối | `Warning` | AdminId, tên tệp gốc (đã cắt ngắn), lý do (extension/MIME/magic bytes/size) |
| Lỗi không xử lý | `Error` | Exception + TraceId (hiển thị TraceId cho người dùng trên trang Error) |

Log ghi ra Console + Debug ở môi trường dev; dùng structured logging dạng `_logger.LogWarning("Login failed for {Username} from {IP}", username, ip)` để tránh log injection.

### 5A.4. Chi tiết kiểm tra magic bytes khi upload ảnh
| Định dạng | Extension cho phép | MIME chấp nhận | Magic number (offset) |
|---|---|---|---|
| JPEG | `.jpg`, `.jpeg` | `image/jpeg` | `FF D8 FF` tại offset 0 |
| PNG | `.png` | `image/png` | `89 50 4E 47 0D 0A 1A 0A` tại offset 0 |
| WebP | `.webp` | `image/webp` | `52 49 46 46` (`RIFF`) tại offset 0 **và** `57 45 42 50` (`WEBP`) tại offset 8 |

Quy trình `LocalFileUploadService.ValidateAsync`: (1) `file.Length > 0 && ≤ 5 MB`; (2) extension (lowercase) thuộc whitelist; (3) `ContentType` khớp extension; (4) đọc 12 byte đầu, so khớp magic number **tương ứng đúng extension** (JPEG đổi đuôi `.png` cũng bị từ chối); (5) lưu tên `Guid.NewGuid():N + ext` vào `wwwroot/uploads/places/`, dùng `Path.GetFileName` và kiểm tra đường dẫn cuối nằm trong thư mục upload để chặn path traversal. Bất kỳ bước nào sai → trả lỗi `ModelState` và ghi log `Warning`.

---
## 6. Chiến lược thiết kế giao diện Responsive (Mobile-First)

- Sử dụng **Bootstrap 5** kết hợp tệp tùy chỉnh `wwwroot/css/site.css` (bảng màu xanh biển Nha Trang – trắng – cát vàng).
- **Trang chủ & Danh sách**: Hệ thống lưới `row-cols-1 row-cols-md-2 row-cols-lg-3` đảm bảo 1 cột trên điện thoại (`375px`), 2 cột trên máy tính bảng (`768px`) và 3 cột trên màn hình lớn (`≥ 992px`).
- **Thanh điều hướng**: Tự động thu gọn thành nút hamburger trên mobile; thanh tìm kiếm dễ thao tác bằng một tay.
- **Trang quản trị (`/Admin`)**: Bảng dữ liệu bọc trong `.table-responsive`, thanh sidebar chuyển sang ngăn kéo `offcanvas` trên màn hình nhỏ.
- **Hình ảnh**: Áp dụng `img-fluid` và `object-fit: cover` với tỷ lệ khung đồng nhất (`aspect-ratio: 16/10`) để không bị méo ảnh trên mọi thiết bị.
