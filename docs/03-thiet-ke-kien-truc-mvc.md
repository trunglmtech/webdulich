# 03. Thiết Kế Kiến Trúc ASP.NET MVC, Phân Quyền & Bảo Mật

Tài liệu trình bày kiến trúc tổng thể theo mô hình **ASP.NET Core 8.0 MVC**, danh sách Model / ViewModel / View / Controller / Service cho mô hình **5 bảng** (`Users`, `Categories`, `Places` + `Articles`, `Reviews`), luồng xử lý HTTP Request, chiến lược xác thực – phân quyền và các lớp bảo mật trọng tâm phục vụ CLO1, CLO2, CLO3 và phản biện CLO4.

---

## 1. Kiến trúc tổng thể ASP.NET MVC

Ứng dụng áp dụng kiến trúc phân lớp gọn nhẹ xoay quanh mô hình **MVC (Model – View – Controller)** kết hợp lớp **Service** và **Entity Framework Core**:

```mermaid
flowchart LR
    Client["Trình duyệt (Mobile / Desktop)"] -->|HTTP/HTTPS Request| MW["ASP.NET Core Middleware Pipeline\n(HTTPS, StaticFiles, Routing,\nRateLimiter, Authentication, Authorization)"]
    MW --> Ctrl["Controller\n(Public Controllers & Admin Area)"]
    Ctrl -->|Gọi nghiệp vụ| Svc["Services Layer\n(PlaceService, CategoryService,\nArticleService, ReviewService,\nDonationService, AuthService, FileUploadService)"]
    Svc -->|EF Core LINQ| DbCtx["Data Layer\n(ApplicationDbContext)"]
    Svc -->|Pending Donate & Lockout| Cache[("IMemoryCache\n(TTL 24h / Lockout)")]
    DbCtx -->|SQL Parameterized| SQL[("SQL Server\nUsers | Categories | Places\nArticles | Reviews")]
    Svc -->|Trả DTO / ViewModel| Ctrl
    Ctrl -->|Bind ViewModel| View["Razor Views (.cshtml)\n(Bootstrap 5 Responsive)"]
    View -->|HTML Response| Client
```

### Vai trò từng thành phần trong mô hình MVC
- **Model (`Models/Entities` & `Models/ViewModels`)**:
  - *Entities* (`User`, `Category`, `Place`, `Article`, `Review`): Ánh xạ trực tiếp tới 5 bảng SQL Server qua EF Core.
  - *ViewModels*: Chứa dữ liệu truyền giữa Controller và View kèm DataAnnotations validation (`[Required]`, `[StringLength]`, `[EmailAddress]`, `[Range(1, 5)]`) — tách biệt khỏi Entity để chống lỗ hổng **Mass Assignment / Overposting**.
- **View (`Views/` & `Areas/Admin/Views/`)**:
  - Sử dụng Razor (`.cshtml`) và Bootstrap 5, chia layout rõ ràng: `_Layout.cshtml` (giao diện du khách) và `_AdminLayout.cshtml` (giao diện quản trị).
  - Dùng Tag Helpers (`asp-controller`, `asp-action`, `asp-for`, `asp-validation-for`) để tự động chèn Anti-Forgery Token và hiển thị lỗi validation.
- **Controller (`Controllers/` & `Areas/Admin/Controllers/`)**:
  - Tiếp nhận request, kiểm tra `ModelState.IsValid`, gọi Service xử lý nghiệp vụ, trả về View, Redirect hoặc mã lỗi HTTP (`404`, `403`, `400`, `429`).

---

## 2. Danh sách Model, ViewModel, Controller, View và Service

### 2.1. Entities & ViewModels

| Nhóm | Lớp | Vai trò |
|---|---|---|
| **Entities** (`Models/Entities/`) | `User`, `Category`, `Place`, `Article`, `Review` | Ánh xạ 3 bảng lõi + 2 bảng mở rộng SQL Server |
| **Domain Constants / Enums** (`Models/Enums/`) | `RegionType`, `RegionLabels`, `ArticleStatus` | Enum 4 khu vực, bảng ánh xạ khóa ASCII ↔ nhãn tiếng Việt và hằng số trạng thái bài viết |
| **Public ViewModels** (`Models/ViewModels/`) | `HomeIndexViewModel`, `PlaceListViewModel`, `PlaceDetailViewModel`, `ArticleListViewModel`, `ArticleDetailViewModel`, `ArticleSubmitViewModel`, `ReviewFormViewModel`, `ReviewItemViewModel`, `DonationRequestViewModel`, `DonationTransferGuideViewModel`, `PagedResult<T>` | Hiển thị trang chủ (ưu tiên bài viết HOT → địa điểm nổi bật → mới nhất), danh sách/chi tiết địa điểm kèm đánh giá, danh sách/chi tiết/form đăng bài viết, form đánh giá và form ủng hộ bài viết |
| **Auth ViewModels** (`Models/ViewModels/Account/`) | `LoginViewModel`, `RegisterViewModel` | Validate đăng nhập, đăng ký (không chứa trường `Role`) |
| **Admin ViewModels** (`Models/ViewModels/Admin/`) | `DashboardViewModel`, `CategoryFormViewModel`, `PlaceFormViewModel`, `AdminPlaceListItemViewModel`, `AdminArticleModerationViewModel`, `PendingDonationViewModel` | Validate form thêm/sửa danh mục & địa điểm, hàng đợi duyệt bài viết và xác nhận ủng hộ |

### 2.2. Controllers & Route

| Khu vực | Controller | Route chính | Phân quyền |
|---|---|---|---|
| **Public** | `HomeController` | `/`, `/Home/Index`, `/Home/Error` | `[AllowAnonymous]` |
| **Public** | `PlacesController` | `/Places` (danh sách + tìm kiếm/lọc danh mục & khu vực), `/Places/Details/{id}` (kèm điểm trung bình & danh sách đánh giá) | `[AllowAnonymous]` |
| **Public** | `ArticlesController` | `/Articles` (danh sách bài viết đã duyệt), `/Articles/{slug}` (chi tiết bài viết), `/Articles/Create` (GET/POST — khách đăng bài viết chờ duyệt) | `[AllowAnonymous]`; `POST /Articles/Create` gắn `[EnableRateLimiting("article-submit")]` |
| **Public** | `ReviewsController` | `POST /Reviews/Submit` (tạo mới hoặc cập nhật đánh giá), `POST /Reviews/Delete/{id}` (xóa đánh giá của chính mình) | `[Authorize]` (bắt buộc đăng nhập) + `[EnableRateLimiting("review-submit")]` |
| **Public** | `DonationsController` | `/Donations/Create/{articleId}` (GET/POST — ủng hộ bài viết & xem hướng dẫn chuyển khoản mô phỏng) | `[AllowAnonymous]` + `[EnableRateLimiting("donate")]` |
| **Account** | `AccountController` | `/Account/Login`, `/Account/Register`, `/Account/Logout` (POST), `/Account/AccessDenied` | `Login`/`Register`/`AccessDenied`: Public; `Logout`: `[Authorize]` |
| **Admin Area** | `AdminBaseController` | Tiền tố `/Admin/...` | `[Area("Admin")]` + `[Authorize(Roles = "Admin")]` |
| **Admin Area** | `DashboardController` | `/Admin` hoặc `/Admin/Dashboard` | `Admin` only |
| **Admin Area** | `CategoriesController` | `/Admin/Categories` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | `Admin` only |
| **Admin Area** | `PlacesController` | `/Admin/Places` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | `Admin` only |
| **Admin Area** | `ArticlesController` | `/Admin/Articles` (`Index`, `Approve/{id}` POST, `Reject/{id}` POST) | `Admin` only |
| **Admin Area** | `DonationsController` | `/Admin/Donations` (`Index`, `Confirm/{requestId}` POST, `Dismiss/{requestId}` POST) | `Admin` only |

### 2.3. Services (`Services/`)

| Service | Trách nhiệm chính |
|---|---|
| `IPasswordHashService` / `BcryptPasswordHashService` | Băm mật khẩu (`HashPassword`) và kiểm tra (`VerifyPassword`) bằng `BCrypt.Net-Next` (work factor 12) |
| `IAuthService` / `AuthService` | Xác thực thông tin đăng nhập, kiểm tra `IsActive`, tạo danh sách `Claim`, xử lý đăng ký kiểm tra trùng lặp |
| `IFileUploadService` / `LocalFileUploadService` | Kiểm tra extension, MIME type, magic bytes, giới hạn 5MB; sinh tên file GUID; lưu & xóa ảnh trong `wwwroot/uploads/` |
| `ISlugService` / `VietnameseSlugService` | Chuyển tên địa điểm / tiêu đề bài viết / danh mục tiếng Việt có dấu sang `slug` không dấu duy nhất |
| `ICategoryService` / `CategoryService` | Truy vấn danh mục, CRUD danh mục kèm kiểm tra ràng buộc trước khi xóa |
| `IPlaceService` / `PlaceService` | **Đã bỏ hoàn toàn phụ thuộc `OwnerType`/`ApprovalStatus`**: truy vấn địa điểm công khai chỉ lọc `IsPublished == true`; hỗ trợ `GetPagedAsync(keyword, categoryId, region, page, pageSize)`, tăng `ViewCount`, CRUD địa điểm cho Admin |
| `IArticleService` / `ArticleService` | Nghiệp vụ bài viết cộng đồng (`Articles`): `SubmitAsync` (tạo bài luôn với `Status = "pending"` theo `ART-INV-1`), `ApproveAsync` (`Status = "approved"`), `RejectAsync` (`Status = "rejected"`), `GetPagedAsync` (chỉ trả `Status == "approved"` theo `ART-INV-2`, ưu tiên `BoostUntil > now`), `GetBySlugAsync`, `ApplyBoostAsync` (chỉ gọi từ luồng xác nhận donate theo `ART-INV-3`) |
| `IReviewService` / `ReviewService` | Nghiệp vụ đánh giá địa điểm (`Reviews`): `CreateOrUpdateAsync(placeId, userId, rating, comment)` (tạo mới hoặc cập nhật bản ghi cũ theo `UQ_Reviews_Place_User`, hiện ngay theo `REV-INV-2`/`REV-INV-3`), `GetByPlaceIdAsync` (sắp xếp `CreatedAt DESC`), `GetAverageRatingAsync` (`AVG(Rating)` + tổng lượt), `DeleteOwnAsync(reviewId, userId)` (chỉ cho phép xóa đánh giá của chính mình) |
| `IDonationService` / `DonationService` | **Đổi đối tượng sang `Articles`**: `CreatePendingRequest(articleId, amount, donorName, note)` (kiểm tra `Articles.Status == "approved"`, lưu `IMemoryCache` TTL 24h), `GetPending()`, `ConfirmAsync(requestId, adminUserId)` (xóa cache nguyên tử + cập nhật `Articles.DonationTotal` và `Articles.BoostUntil`), `Dismiss(requestId, adminUserId)` |

### 2.4. Quy tắc truy vấn công khai & sắp xếp
- **Địa điểm công khai (`IPlaceService`)**: chỉ cần điều kiện `p.IsPublished == true` (không còn phụ thuộc `OwnerType` hay `ApprovalStatus`).
- **Bài viết công khai (`IArticleService`)**: chỉ cần điều kiện `a.Status == "approved"`.
- **Đánh giá công khai (`IReviewService`)**: lấy toàn bộ `Reviews` của `PlaceId`, sắp xếp `CreatedAt DESC`; điểm trung bình = `AVG(Rating)` (làm tròn 1 chữ số thập phân khi hiển thị).
- **Trang chủ**: ưu tiên bài viết đang boost (`Articles.Status == "approved" && BoostUntil != null && BoostUntil > now`) → địa điểm nổi bật (`Places.IsPublished && Places.IsFeatured`) → mới nhất (`CreatedAt DESC`).

### 2.5. Bảng ánh xạ tái cấu trúc từ mã nguồn cũ (PR #12 / #13 / #14)

Để chuyển đổi an toàn từ thiết kế 3 bảng cũ sang mô hình 5 bảng mới mà không làm vỡ CI, các thành phần đã merge sẽ được thay thế theo bảng ánh xạ sau:

| Code hiện có (đã merge) | Thay bằng (mô hình mới) | Ghi chú |
|---|---|---|
| `TouristPostService` / `ITouristPostService` (tạo bản ghi `Places` chờ duyệt) | `ArticleService` / `IArticleService` (tạo `Articles`, `Status = pending`) | Bỏ hoàn toàn việc tạo `Places` từ phía khách |
| `ModerationController` (duyệt `Places` có `OwnerType = tourist`) | `Admin/ArticlesController` (duyệt `Articles`) | Bài viết là đối tượng được duyệt, không phải địa điểm |
| `DonationService` (cộng `Places.DonationTotal`, `Places.BoostUntil`) | `DonationService` (cộng `Articles.DonationTotal`, `Articles.BoostUntil`) | Giữ nguyên bảng giá 30k/50k/100k/200k |
| `PlaceService` lọc `OwnerType` + `ApprovalStatus` | `PlaceService` chỉ lọc `IsPublished` | Địa điểm không còn phân biệt chủ sở hữu |
| `Views/Places/SubmitReview.cshtml` (form "gửi bài review" tạo địa điểm) | `Views/Articles/Create.cshtml` (form đăng bài viết) | Đổi tên route/khóa hiển thị |
| `Views/Places/Details.cshtml` khối đánh giá placeholder | Khối đánh giá thật từ `Reviews` | Đánh giá không qua duyệt |

**Thứ tự thực hiện để tránh vỡ CI**:
1. **PR #18**: Tạo migration thêm 2 bảng `Articles` và `Reviews` cùng Entity/DbContext.
2. **PR #19**: Chuyển luồng khách đăng bài và Admin duyệt bài sang `ArticleService` + `ArticlesController` + `Admin/ArticlesController`.
3. **PR #20**: Triển khai `ReviewService` + `ReviewsController` và khối đánh giá thật trên `Views/Places/Details.cshtml`.
4. **PR #21**: Chuyển `DonationService` sang `Articles`, đơn giản hóa `PlaceService` (chỉ lọc `IsPublished`) và dọn dẹp cột legacy.

---

## 3. Luồng xử lý Request chi tiết

### 3.1. Luồng khách đăng bài viết → Admin duyệt → Hiển thị công khai

```mermaid
sequenceDiagram
    actor Guest as Khách du lịch
    participant PubCtrl as ArticlesController
    participant Svc as ArticleService
    participant DB as SQL Server (Articles)
    actor Admin as Quản trị viên
    participant AdmCtrl as Admin ArticlesController

    Guest->>PubCtrl: POST /Articles/Create (Title, Content, Region, Image, CSRF)
    PubCtrl->>PubCtrl: Kiểm tra RateLimit (3/10p/IP), CSRF, ModelState
    PubCtrl->>Svc: SubmitAsync(model, currentUserId?)
    Svc->>DB: INSERT Articles (Status='pending', DonationTotal=0)
    DB-->>Svc: OK (ArticleId)
    Svc-->>PubCtrl: Đã tiếp nhận (chưa hiển thị công khai)
    PubCtrl-->>Guest: Thông báo bài viết đang chờ duyệt

    Admin->>AdmCtrl: GET /Admin/Articles (Role=Admin)
    AdmCtrl->>DB: SELECT Articles WHERE Status='pending'
    DB-->>AdmCtrl: Danh sách chờ duyệt
    Admin->>AdmCtrl: POST /Admin/Articles/Approve/{id} (CSRF)
    AdmCtrl->>Svc: ApproveAsync(id, adminId)
    Svc->>DB: UPDATE Articles SET Status='approved', UpdatedAt=SYSUTCDATETIME()
    DB-->>Svc: OK
    Svc-->>AdmCtrl: Đã duyệt
    AdmCtrl-->>Admin: Redirect /Admin/Articles (bài viết hiện công khai ngay)
```

### 3.2. Luồng người dùng gửi đánh giá địa điểm → Hiển thị ngay

```mermaid
sequenceDiagram
    actor User as Người dùng (đã đăng nhập)
    participant Ctrl as ReviewsController
    participant Svc as ReviewService
    participant DB as SQL Server (Reviews)

    User->>Ctrl: POST /Reviews/Submit (PlaceId, Rating 1-5, Comment, CSRF)
    Ctrl->>Ctrl: Kiểm tra [Authorize], RateLimit (10/10p/user+IP), CSRF, ModelState
    Ctrl->>Svc: CreateOrUpdateAsync(placeId, userId, rating, comment)
    Svc->>DB: Kiểm tra Place công khai & tìm Review theo (PlaceId, UserId)
    alt Chưa có đánh giá của user cho địa điểm này
        Svc->>DB: INSERT Reviews (PlaceId, UserId, Rating, Comment)
    else Đã có đánh giá trước đó (UQ_Reviews_Place_User)
        Svc->>DB: UPDATE Reviews SET Rating=@r, Comment=@c, UpdatedAt=SYSUTCDATETIME()
    end
    DB-->>Svc: OK
    Svc-->>Ctrl: Thành công
    Ctrl-->>User: Redirect /Places/Details/{placeId} (đánh giá hiện ngay, cập nhật AVG)
```

### 3.3. Luồng khách ủng hộ (donate) bài viết → Admin xác nhận → Đẩy bài lên đầu (HOT)

```mermaid
sequenceDiagram
    actor Guest as Khách du lịch
    participant DonCtrl as DonationsController
    participant Svc as DonationService
    participant Cache as IMemoryCache (TTL 24h)
    actor Admin as Quản trị viên
    participant AdmDon as Admin DonationsController
    participant DB as SQL Server (Articles)

    Guest->>DonCtrl: POST /Donations/Create/{articleId} (Mức 30k-200k + CSRF)
    DonCtrl->>DonCtrl: Kiểm tra RateLimit donate, CSRF, ModelState
    DonCtrl->>Svc: CreatePendingRequest(articleId, amount, donorName)
    Svc->>Cache: Lưu yêu cầu chờ xác nhận kèm mã tham chiếu (TTL 24h)
    Svc-->>DonCtrl: Trả hướng dẫn chuyển khoản mô phỏng
    DonCtrl-->>Guest: Hiển thị hướng dẫn chuyển khoản & mã tham chiếu

    Admin->>AdmDon: POST /Admin/Donations/Confirm/{requestId} (Role=Admin, CSRF)
    AdmDon->>Svc: ConfirmAsync(requestId, adminId)
    Svc->>Cache: TryRemove(requestId) nguyên tử (chống bấm đúp)
    Svc->>DB: UPDATE Articles SET DonationTotal += @amount, BoostUntil = max(now, BoostUntil) + @days
    DB-->>Svc: OK
    Svc-->>AdmDon: Thành công
    AdmDon-->>Admin: Redirect /Admin/Donations (bài viết gắn badge HOT và lên đầu)
```

---

## 4. Chiến lược xác thực & phân quyền (Authentication & Authorization)

### 4.1. Cookie Authentication
Dự án sử dụng **ASP.NET Core Cookie Authentication** (`NhaTrangTravel.Auth`, `HttpOnly = true`, `SameSite = Lax`, `ExpireTimeSpan = 2 giờ`, `SlidingExpiration = true`, kiểm tra lại `Users.IsActive` qua `OnValidatePrincipal`).

### 4.2. Phân quyền theo vai trò (`Role-Based Access Control`)
- Khu vực quản trị (`/Admin/*`): kế thừa `AdminBaseController` gắn `[Area("Admin")]` và `[Authorize(Roles = "Admin")]` (chưa đăng nhập → 302 `/Account/Login`; `User` → 403 `/Account/AccessDenied`).
- Nghiệp vụ đánh giá (`/Reviews/*`): gắn `[Authorize]` (chưa đăng nhập → 302 `/Account/Login`), đồng thời kiểm tra quyền sở hữu `review.UserId == currentUserId` ở tầng Service khi sửa/xóa.

### 4.3. Hash mật khẩu
Sử dụng **BCrypt (`BCrypt.Net-Next`, work factor = 12)** với salt ngẫu nhiên 128-bit, giới hạn mật khẩu 72 byte UTF-8.

---

## 5. Bảo mật, Rate Limit & Logging

### 5.1. Rate limiting & chống spam (NFR-09, NFR-10, NFR-11, NFR-12)
Cấu hình **ASP.NET Core RateLimiter** (`Microsoft.AspNetCore.RateLimiting`), vượt ngưỡng trả HTTP `429 Too Many Requests` và ghi log `Warning`:

| Policy | Endpoint áp dụng | Ngưỡng giới hạn | Khóa phân vùng (Partition Key) |
|---|---|---|---|
| `"login"` | `POST /Account/Login`, `POST /Account/Register` | **10 request / phút** | IP |
| `"article-submit"` | `POST /Articles/Create` | **3 bài / 10 phút** | IP |
| `"review-submit"` | `POST /Reviews/Submit` | **10 lần / 10 phút** | `UserId + IP` |
| `"donate"` | `POST /Donations/Create/{articleId}` | **10 request / phút** | IP |

Ngoài ra, `LoginThrottle` dùng `IMemoryCache` khóa tạm **15 phút** sau **5 lần đăng nhập sai liên tiếp**.

### 5.2. Bảo mật riêng cho tính năng Đánh giá (`Reviews`)
- **Chống spam**: kết hợp rate limit **10 lần / 10 phút / user + IP** và ràng buộc duy nhất `UQ_Reviews_Place_User` (mỗi người dùng chỉ giữ tối đa 1 bản ghi đánh giá trên mỗi địa điểm, không thể tạo hàng loạt bản ghi để thao túng điểm trung bình).
- **Chống XSS**: toàn bộ nội dung `Comment` và tên tác giả được Razor tự động HTML-encode; **cấm dùng `@Html.Raw(...)`** với dữ liệu người dùng.
- **Kiểm soát quyền sở hữu (IDOR prevention)**: mọi thao tác cập nhật hoặc xóa đánh giá (`CreateOrUpdateAsync`, `DeleteOwnAsync`) lấy `UserId` trực tiếp từ `ClaimsPrincipal` trên server (không tin `UserId` từ form). Nếu người dùng cố sửa/xóa `reviewId` không thuộc về mình → trả về HTTP `403 Forbidden` hoặc `404 Not Found`.
- **Chống CSRF & Validation**: mọi form đánh giá đều yêu cầu Anti-Forgery Token và kiểm tra `Rating` trong khoảng `[1..5]`, `Comment` tối đa `1000` ký tự.

### 5.3. Các biện pháp bảo mật nền tảng & Upload ảnh
- **CSRF**: kích hoạt `[AutoValidateAntiforgeryToken]` toàn cục.
- **SQL Injection**: 100% truy vấn dùng EF Core LINQ tham số hóa.
- **Upload ảnh (`LocalFileUploadService`)**: kiểm tra dung lượng `<= 5 MB`, whitelist `.jpg`, `.jpeg`, `.png`, `.webp`, MIME type, **magic bytes** đầu tệp và đổi tên bằng `Guid.NewGuid()`.
- **Logging (`ILogger<T>`)**: ghi structured log cho đăng nhập thất bại, khóa tạm, vượt rate limit (429), duyệt/từ chối bài viết, xác nhận donate và thao tác CRUD Admin; tuyệt đối không log mật khẩu hay token.

---

## 6. Chiến lược thiết kế giao diện Responsive (Mobile-First)
- Sử dụng **Bootstrap 5** kết hợp `wwwroot/css/site.css`, đảm bảo hiển thị chuẩn trên 4 breakpoint: `375px`, `768px`, `1024px`, `1440px`.
- Bảng dữ liệu quản trị bọc `.table-responsive`, sidebar chuyển sang `offcanvas` trên mobile.
