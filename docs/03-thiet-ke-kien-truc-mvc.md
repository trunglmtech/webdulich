# 03. Thiết Kế Kiến Trúc ASP.NET MVC, Phân Quyền & Bảo Mật

Tài liệu trình bày kiến trúc tổng thể theo mô hình **ASP.NET Core 8.0 MVC**, danh sách Model / ViewModel / View / Controller / Service dự kiến, luồng xử lý HTTP Request, chiến lược xác thực – phân quyền và các lớp bảo mật trọng tâm phục vụ CLO1, CLO2, CLO3 và phản biện CLO4.

---

## 1. Kiến trúc tổng thể ASP.NET MVC

Ứng dụng áp dụng kiến trúc phân lớp gọn nhẹ xoay quanh mô hình **MVC (Model – View – Controller)** kết hợp lớp **Service** và **Entity Framework Core**:

```mermaid
flowchart LR
    Client["Trình duyệt (Mobile / Desktop)"] -->|HTTP/HTTPS Request| MW["ASP.NET Core Middleware Pipeline\n(HTTPS, StaticFiles, Routing,\nAuthentication, Authorization)"]
    MW --> Ctrl["Controller\n(Public Controllers & Admin Area)"]
    Ctrl -->|Gọi nghiệp vụ| Svc["Services Layer\n(PlaceService, CategoryService,\nTouristPostService, DonationService,\nAuthService, FileUploadService)"]
    Svc -->|EF Core LINQ| DbCtx["Data Layer\n(ApplicationDbContext)"]
    Svc -->|Pending Donate & Spam Limit| Cache[("IMemoryCache\n(TTL 24h / Rate Counter)")]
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
| **Entities** (`Models/Entities/`) | `User`, `Category`, `Place` | Ánh xạ 3 bảng CSDL SQL Server (`Place` bổ sung 8 cột mở rộng cho review, donate và 4 khu vực) |
| **Domain Constants / Enums** (`Models/Enums/`) | `RegionType`, `RegionLabels` | Enum 4 khu vực và bảng ánh xạ khóa ASCII ↔ nhãn tiếng Việt |
| **Public ViewModels** (`Models/ViewModels/`) | `HomeIndexViewModel`, `PlaceListViewModel`, `PlaceDetailViewModel`, `PagedResult<T>`, `TouristPostFormViewModel`, `DonationRequestViewModel`, `DonationTransferGuideViewModel` | Hiển thị trang chủ (ưu tiên bài HOT), danh sách lọc danh mục & khu vực, chi tiết địa điểm, form gửi bài review và form ủng hộ |
| **Auth ViewModels** (`Models/ViewModels/Account/`) | `LoginViewModel`, `RegisterViewModel` | Validate đăng nhập, đăng ký (không chứa trường `Role`) |
| **Admin ViewModels** (`Models/ViewModels/Admin/`) | `DashboardViewModel`, `CategoryFormViewModel`, `PlaceFormViewModel`, `AdminPlaceListItemViewModel`, `PendingTouristPostViewModel`, `PendingDonationViewModel` | Validate form thêm/sửa danh mục & địa điểm (gồm `Region`, `IFormFile? ImageFile`), hàng đợi duyệt bài review và xác nhận ủng hộ |

### 2.2. Controllers & Route dự kiến

| Khu vực | Controller | Route chính | Phân quyền |
|---|---|---|---|
| **Public** | `HomeController` | `/`, `/Home/Index`, `/Home/Error` | `[AllowAnonymous]` |
| **Public** | `PlacesController` | `/Places` (danh sách + tìm kiếm/lọc danh mục & khu vực), `/Places/Details/{id}` (hoặc `/dia-diem/{slug}`) | `[AllowAnonymous]` |
| **Public** | `TouristPostsController` | `/Reviews/Create` (GET/POST — khách gửi bài review chờ duyệt) | `[AllowAnonymous]` + `[EnableRateLimiting("tourist-post")]` |
| **Public** | `DonationsController` | `/Donations/Create/{placeId}` (GET/POST — chọn mức ủng hộ & xem hướng dẫn chuyển khoản mô phỏng) | `[AllowAnonymous]` + `[EnableRateLimiting("donate")]` |
| **Account** | `AccountController` | `/Account/Login` (GET/POST), `/Account/Register` (GET/POST), `/Account/Logout` (POST), `/Account/AccessDenied` (GET) | `Login`/`Register`/`AccessDenied`: Public; `Logout`: `[Authorize]` |
| **Admin Area** | `AdminBaseController` (base) | Tiền tố `/Admin/...` | `[Area("Admin")]` + `[Authorize(Roles = "Admin")]` |
| **Admin Area** | `DashboardController` | `/Admin` hoặc `/Admin/Dashboard` | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `CategoriesController` | `/Admin/Categories` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `PlacesController` | `/Admin/Places` (`Index`, `Create`, `Edit/{id}`, `Delete/{id}`) | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `TouristPostsController` | `/Admin/TouristPosts` (`Index`, `Approve/{id}` POST, `Reject/{id}` POST) | Kế thừa `AdminBaseController` (`Admin` only) |
| **Admin Area** | `DonationsController` | `/Admin/Donations` (`Index`, `Confirm/{requestId}` POST, `Dismiss/{requestId}` POST) | Kế thừa `AdminBaseController` (`Admin` only) |

### 2.3. Views dự kiến

| Thư mục View | Các file Razor chính | Mục đích |
|---|---|---|
| `Views/Shared/` | `_Layout.cshtml`, `_ValidationScriptsPartial.cshtml`, `_Pagination.cshtml`, `_ToastAlert.cshtml`, `Error.cshtml`, `NotFound.cshtml` | Khung chung responsive, thanh điều hướng, phân trang, thông báo |
| `Views/Home/` | `Index.cshtml` | Hero banner Nha Trang, danh mục nổi bật, top địa điểm nổi bật (ưu tiên bài HOT) |
| `Views/Places/` | `Index.cshtml`, `Details.cshtml` | Tìm kiếm/lọc theo danh mục & 4 khu vực + phân trang; trang chi tiết địa điểm, điểm sao review, tổng ủng hộ, nút Ủng hộ & gợi ý liên quan |
| `Views/TouristPosts/` | `Create.cshtml`, `Submitted.cshtml` | Form khách gửi bài review (không cần đăng nhập) & màn hình thông báo đã tiếp nhận chờ duyệt |
| `Views/Donations/` | `Create.cshtml`, `Guide.cshtml` | Form chọn 4 mức ủng hộ & màn hình hướng dẫn chuyển khoản mô phỏng kèm mã tham chiếu |
| `Views/Account/` | `Login.cshtml`, `Register.cshtml`, `AccessDenied.cshtml` | Form đăng nhập/đăng ký và trang thông báo từ chối quyền (403) |
| `Areas/Admin/Views/Shared/` | `_AdminLayout.cshtml` | Layout sidebar quản trị (responsive offcanvas trên mobile) |
| `Areas/Admin/Views/Dashboard/` | `Index.cshtml` | Thẻ thống kê tổng quan (gồm số bài chờ duyệt & yêu cầu donate chờ xác nhận) & bảng địa điểm mới nhất |
| `Areas/Admin/Views/Categories/` | `Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml` | Quản trị danh mục loại địa điểm |
| `Areas/Admin/Views/Places/` | `Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Delete.cshtml` | Quản trị địa điểm du lịch (gồm chọn khu vực `Region`) kèm preview ảnh |
| `Areas/Admin/Views/TouristPosts/` | `Index.cshtml` | Danh sách bài review khách gửi (lọc `pending` / `approved` / `rejected`) kèm nút Duyệt / Từ chối |
| `Areas/Admin/Views/Donations/` | `Index.cshtml` | Danh sách yêu cầu ủng hộ đang chờ xác nhận trong `IMemoryCache` kèm nút Xác nhận đã nhận tiền |

### 2.4. Services dự kiến (`Services/`)

| Service | Trách nhiệm chính |
|---|---|
| `IPasswordHashService` / `BcryptPasswordHashService` | Băm mật khẩu (`HashPassword`) và kiểm tra (`VerifyPassword`) bằng `BCrypt.Net-Next` |
| `IAuthService` / `AuthService` | Xác thực thông tin đăng nhập, kiểm tra `IsActive`, tạo danh sách `Claim`, xử lý đăng ký kiểm tra trùng lặp |
| `IFileUploadService` / `LocalFileUploadService` | Kiểm tra extension, MIME type, magic bytes, giới hạn 5MB; sinh tên file GUID; lưu & xóa ảnh trong `wwwroot/uploads/places/` |
| `ISlugService` / `VietnameseSlugService` | Chuyển tên địa điểm/danh mục tiếng Việt có dấu sang `slug` không dấu duy nhất |
| `IPlaceService` / `PlaceService` | Truy vấn công khai `GetPagedAsync(keyword, categoryId, region, page, pageSize)` sắp xếp ưu tiên bài HOT (`BoostUntil > now`), tăng `ViewCount`, CRUD địa điểm cho Admin |
| `ICategoryService` / `CategoryService` | Truy vấn danh mục, CRUD danh mục kèm kiểm tra ràng buộc trước khi xóa |
| `ITouristPostService` / `TouristPostService` | `SubmitAsync` (validate, chống spam IP/ngày, tạo `Place` với `OwnerType = 'tourist'`, `ApprovalStatus = 'pending'`, `IsPublished = false`), `GetPendingAsync`, `ApproveAsync`, `RejectAsync` |
| `IDonationService` / `DonationService` | `CreatePendingRequest` (validate 4 mức tiền, lưu `IMemoryCache` TTL 24h), `GetPending` cho Admin, `ConfirmAsync` (xác nhận nguyên tử: xóa cache nguyên tử + `UPDATE` cộng `DonationTotal`/`BoostUntil`), `Dismiss` (hủy yêu cầu chờ mồ côi khỏi cache, không chạm CSDL) |

### 2.5. Thiết kế chi tiết các thành phần mở rộng (Review, Donate, 4 Khu vực)

#### a) Phân loại 4 khu vực (`RegionType` & `RegionLabels`)
- Sử dụng enum `RegionType` kết hợp lớp ánh xạ `RegionLabels` để tách khóa ASCII lưu trong SQL Server khỏi nhãn tiếng Việt hiển thị trên UI:

| Giá trị Enum (`RegionType`) | Khóa ASCII lưu cột `Places.Region` | Nhãn tiếng Việt (`RegionLabels`) |
|---|---|---|
| `RegionType.NhaTrang` | `"nha-trang"` | `"Nha Trang"` *(trung tâm)* |
| `RegionType.BacNhaTrang` | `"bac-nha-trang"` | `"Bắc Nha Trang"` |
| `RegionType.NamNhaTrang` | `"nam-nha-trang"` | `"Nam Nha Trang"` |
| `RegionType.TayNhaTrang` | `"tay-nha-trang"` | `"Tây Nha Trang"` |

- `RegionLabels.TryNormalize(string? rawRegion, out string? normalizedKey)`: nếu tham số query `region` không nằm trong 4 khóa hợp lệ → trả về `null` và **fallback hiển thị tất cả khu vực** (không ném lỗi).

#### b) Mở rộng `PlaceService` (quy tắc truy vấn công khai, lọc khu vực & ưu tiên bài HOT)
- Chữ ký truy vấn danh sách công khai:
  ```csharp
  Task<PagedResult<PlaceListItemViewModel>> GetPagedAsync(
      string? keyword, int? categoryId, string? region, int page, int pageSize);
  ```
- **Quy tắc truy vấn công khai bắt buộc (bảo toàn `INV-3`)**:
  - **MỌI** truy vấn công khai (Trang chủ `/`, Danh sách/Tìm kiếm `/Places`, Chi tiết `/Places/Details/{id}`, Gợi ý liên quan) **PHẢI** lọc đồng thời:
    ```sql
    WHERE IsPublished = 1 AND ApprovalStatus = N'approved'
    ```
    (trong EF Core: `.Where(p => p.IsPublished && p.ApprovalStatus == "approved")`).
  - Truy vấn duy nhất được phép nhìn thấy bản ghi `pending`/`rejected` là khu vực quản trị `/Admin/Places` và `/Admin/TouristPosts` (đã bảo vệ bởi `[Authorize(Roles = "Admin")]`), và phải hiển thị rõ bộ lọc trạng thái `ApprovalStatus`.
  - **Quy tắc `/Admin/Places/Edit`**: Admin được phép sửa thông tin mọi bản ghi (kể cả bài đang `pending`), **nhưng** khi sửa bài `pending` hoặc `rejected` thì **không được phép tự động đặt `IsPublished = true`** (sẽ vi phạm `CK_Places_PublishedRequiresApproved`); muốn xuất bản bài khách bắt buộc phải đi qua action **Duyệt** (`ApproveAsync`).
- **Thứ tự sắp xếp ưu tiên** (áp dụng thống nhất cho cả **Trang chủ** và **Trang danh sách**):
  ```csharp
  var now = DateTime.UtcNow;
  var ordered = query
      .Where(p => p.IsPublished && p.ApprovalStatus == "approved")
      .OrderByDescending(p => p.BoostUntil != null && p.BoostUntil > now) // 1. đang HOT
      .ThenByDescending(p => p.IsFeatured)                                // 2. nổi bật
      .ThenByDescending(p => p.CreatedAt)                                 // 3. mới nhất
      .ThenByDescending(p => p.Id);                                       // ổn định kết quả
  ```
  > **Lưu ý bẫy LINQ/EF Core với `NULL`**: `BoostUntil` là `NULL` hoặc đã hết hạn (`<= now`) **KHÔNG** được xếp như đang boost. Bắt buộc dùng biểu thức boolean `p.BoostUntil != null && p.BoostUntil > now` như trên; **KHÔNG** dùng `OrderByDescending(p => p.BoostUntil)` vì giá trị `NULL` hoặc mốc đã hết hạn có thể chèn sai vị trí tùy collation/cách sắp xếp `DESC`.
- Khi `p.BoostUntil.HasValue && p.BoostUntil.Value > DateTime.UtcNow`, View hiển thị badge **HOT**; khi hết hạn boost, bài tự động mất badge và quay về thứ tự thường.

#### c) `TouristPostService` (Khách gửi bài review & Admin duyệt)
- **`SubmitAsync(TouristPostFormViewModel model, string? clientIp)`**:
  1. Kiểm tra dữ liệu đầu vào (`Name`, `CategoryId`, `Region`, `Summary`, `Description`, `Address`, `Rating` 1–5, `AuthorName`, `AuthorEmail` tùy chọn).
  2. Kiểm tra bộ đếm chống spam theo IP/ngày trong `IMemoryCache` (key `tourist-post-daily:{ip}:{yyyyMMdd}`, tối đa 5 bài/IP/ngày theo NFR-10).
  3. Nếu có `ImageFile`, gọi `LocalFileUploadService` kiểm tra định dạng/magic bytes/≤ 5MB và lưu ảnh.
  4. Sinh `Slug` duy nhất qua `VietnameseSlugService` và tạo bản ghi `Place` tuân thủ `INV-4`: `OwnerType = "tourist"`, `ApprovalStatus = "pending"`, `IsPublished = false`, `IsFeatured = false`, `DonationTotal = 0`, `CreatedByUserId` gán về tài khoản Admin hệ thống mặc định (bảo toàn khóa ngoại `NOT NULL` trong mô hình 3 bảng).
- **`ApproveAsync(int placeId, int adminUserId)`**: Kiểm tra bản ghi tồn tại và là bài khách (`OwnerType == "tourist"`), cập nhật `IsPublished = true`, `ApprovalStatus = "approved"`, `UpdatedAt = DateTime.UtcNow`, lưu CSDL và ghi log `Information`.
- **`RejectAsync(int placeId, int adminUserId)`**: Đặt `IsPublished = false`, `ApprovalStatus = "rejected"` (tuân thủ `INV-5`), `UpdatedAt = DateTime.UtcNow`, lưu CSDL và ghi log `Information`.

#### d) `DonationService` (Donate mô phỏng, chống race condition & action `Dismiss`)
- Bảng quy đổi cố định trong service (từ chối mọi mức tiền khác):
  - `30.000đ` → `7 ngày`
  - `50.000đ` → `15 ngày`
  - `100.000đ` → `30 ngày`
  - `200.000đ` → `60 ngày`
- **`CreatePendingRequest(int placeId, decimal amount, string? donorName, string? note)`**:
  - Kiểm tra `placeId` tồn tại và đang công khai (`IsPublished == true && ApprovalStatus == "approved"`); kiểm tra `amount` thuộc 4 mức cho phép.
  - Tạo đối tượng `PendingDonationItem` kèm `RequestId` / mã tham chiếu chuyển khoản duy nhất (vd: `NT-DN-{8 ký tự}`), lưu vào `IMemoryCache` với **TTL 24 giờ** (quản lý danh sách khóa chờ an toàn luồng qua `ConcurrentDictionary`).
  - Trả về thông tin hướng dẫn chuyển khoản mô phỏng (tên tài khoản, nội dung chuyển khoản chứa mã tham chiếu, số tiền, số ngày đẩy dự kiến) — **không tích hợp cổng thanh toán thật**.
- **`GetPending()`**: Trả danh sách các `PendingDonationItem` còn hạn trong `IMemoryCache` cho trang `/Admin/Donations`.
- **`ConfirmAsync(string requestId, int adminUserId)` (chống race condition / bấm đúp)**:
  - **Bước 1 — Lấy & xóa yêu cầu khỏi cache nguyên tử**: Thực hiện thao tác `TryRemove(requestId, out var item)` nguyên tử (chỉ trả về `true` đúng **1 lần duy nhất**, kể cả khi 2 Admin xác nhận cùng lúc hoặc 1 Admin bấm đúp). Nếu `TryRemove` thất bại (request đã được xử lý hoặc hết hạn) → dừng ngay và **không cộng tiền**.
  - **Bước 2 — Cập nhật CSDL nguyên tử trong 1 transaction**: Thực thi câu lệnh `UPDATE` nguyên tử (tránh lỗi read-modify-write mất cộng dồn):
    ```sql
    UPDATE dbo.Places
    SET DonationTotal = DonationTotal + @amount,
        BoostUntil = DATEADD(day, @days,
            CASE WHEN BoostUntil IS NULL OR BoostUntil < SYSUTCDATETIME()
                 THEN SYSUTCDATETIME()
                 ELSE BoostUntil END),
        UpdatedAt = SYSUTCDATETIME()
    WHERE Id = @id;
    ```
  - Ghi log `Information` gồm `RequestId`, `PlaceId`, `Amount`, `BoostDays`, `AdminId`.
- **`Dismiss(string requestId, int adminUserId)` (`POST /Admin/Donations/Dismiss/{requestId}`)**:
  - Cho phép Admin từ chối/xóa một yêu cầu ủng hộ chờ xác nhận bị mồ côi (ví dụ khách tạo yêu cầu nhưng không chuyển khoản hoặc nhập sai).
  - Action này **chỉ xóa yêu cầu khỏi `IMemoryCache`** và ghi log `Information`, **tuyệt đối không chạm vào `Places.DonationTotal` hay `Places.BoostUntil`**.
- **Giới hạn của `IMemoryCache` (đánh đổi để giữ đúng 3 bảng)**:
  1. **Mất danh sách chờ khi restart app / recycle pool**.
  2. **Không chạy được nhiều instance** (scale-out) vì cache nằm trong bộ nhớ cục bộ.
  3. **Không có lịch sử giao dịch, không đối soát được** theo từng lần ủng hộ.
  4. **Không có bảo mật nghiệp vụ tài chính** (không hỗ trợ hoàn tiền tự động).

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

### 3.2. Luồng khách gửi bài review → Admin duyệt → Hiển thị công khai

```mermaid
sequenceDiagram
    actor Guest as Khách du lịch
    participant PubCtrl as TouristPostsController
    participant Svc as TouristPostService
    participant DB as SQL Server (Places)
    actor Admin as Quản trị viên
    participant AdmCtrl as Admin TouristPostsController

    Guest->>PubCtrl: POST /Reviews/Create (Form + Rating 1-5 + Region + CSRF)
    PubCtrl->>PubCtrl: Kiểm tra RateLimit, CSRF, ModelState
    PubCtrl->>Svc: SubmitAsync(model, ip)
    Svc->>Svc: Kiểm tra giới hạn IP/ngày & validate ảnh (nếu có)
    Svc->>DB: INSERT Places (OwnerType=tourist, ApprovalStatus=pending, IsPublished=0)
    DB-->>Svc: OK (PlaceId)
    Svc-->>PubCtrl: Đã tiếp nhận (chưa hiển thị công khai)
    PubCtrl-->>Guest: Thông báo bài đang chờ duyệt

    Admin->>AdmCtrl: GET /Admin/TouristPosts (Role=Admin)
    AdmCtrl->>DB: SELECT Places WHERE ApprovalStatus=pending
    DB-->>AdmCtrl: Danh sách chờ duyệt
    Admin->>AdmCtrl: POST /Admin/TouristPosts/Approve/{id} (CSRF)
    AdmCtrl->>Svc: ApproveAsync(id, adminId)
    Svc->>DB: UPDATE Places SET IsPublished=1, ApprovalStatus=approved
    DB-->>Svc: OK
    Svc-->>AdmCtrl: Đã duyệt
    AdmCtrl-->>Admin: Redirect /Admin/TouristPosts (bài hiện công khai ngay)
```

### 3.3. Luồng khách ủng hộ (donate) → Admin xác nhận → Đẩy bài lên đầu (HOT)

```mermaid
sequenceDiagram
    actor Guest as Khách du lịch
    participant DonCtrl as DonationsController
    participant Svc as DonationService
    participant Cache as IMemoryCache (TTL 24h)
    actor Admin as Quản trị viên
    participant AdmDon as Admin DonationsController
    participant DB as SQL Server (Places)

    Guest->>DonCtrl: POST /Donations/Create/{placeId} (Chọn mức tiền 30k-200k + CSRF)
    DonCtrl->>DonCtrl: Kiểm tra RateLimit donate, CSRF, ModelState
    DonCtrl->>Svc: CreatePendingRequest(placeId, amount, donorName)
    Svc->>Cache: Lưu yêu cầu chờ xác nhận kèm mã tham chiếu (TTL 24h)
    Svc-->>DonCtrl: Trả hướng dẫn chuyển khoản mô phỏng
    DonCtrl-->>Guest: Hiển thị hướng dẫn chuyển khoản & mã tham chiếu

    Admin->>AdmDon: GET /Admin/Donations (Role=Admin)
    AdmDon->>Svc: GetPending()
    Svc->>Cache: Đọc danh sách chờ xác nhận
    Cache-->>AdmDon: Danh sách yêu cầu đang chờ
    Admin->>AdmDon: POST /Admin/Donations/Confirm/{requestId} (CSRF)
    AdmDon->>Svc: ConfirmAsync(requestId, adminId)
    Svc->>DB: UPDATE Places SET DonationTotal += amount, BoostUntil = max(now, BoostUntil) + N ngày
    DB-->>Svc: OK
    Svc->>Cache: Xóa yêu cầu đã xác nhận
    Svc-->>AdmDon: Thành công
    AdmDon-->>Admin: Redirect /Admin/Donations (bài gắn badge HOT và lên đầu danh sách)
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

### 5A.1. Rate limiting & chống brute-force / chống spam (NFR-09, NFR-10, NFR-11)
- **Tầng 1 – ASP.NET Core RateLimiter** (`Microsoft.AspNetCore.RateLimiting`, có sẵn trong .NET 8) cấu hình các policy cố định theo IP, vượt ngưỡng trả HTTP `429 Too Many Requests`:
  - Policy `"login"` *(fixed window)*: **10 request / phút / IP**, gắn `[EnableRateLimiting("login")]` trên `POST /Account/Login` và `POST /Account/Register`.
  - Policy `"tourist-post"` *(fixed window)*: **5 request / giờ / IP**, gắn `[EnableRateLimiting("tourist-post")]` trên `POST /Reviews/Create` nhằm chặn spam gửi bài review hàng loạt (NFR-11).
  - Policy `"donate"` *(fixed window)*: **10 request / phút / IP**, gắn `[EnableRateLimiting("donate")]` trên `POST /Donations/Create/{placeId}` nhằm chặn tạo rác hàng đợi ủng hộ trong `IMemoryCache` (NFR-11).
- **Tầng 2 – Bộ đếm trong `IMemoryCache` (không thêm bảng)**:
  - **Chống brute-force đăng nhập**: `LoginAttemptService` dùng `IMemoryCache` (key `login-fail:{username}`) đếm lần sai; **sai 5 lần liên tiếp → khóa tạm 15 phút**, thành công thì reset bộ đếm. Thông báo vẫn dùng câu chung để không lộ tài khoản tồn tại hay không.
  - **Chống spam bài gửi theo ngày (NFR-10)**: `TouristPostService` kiểm tra key `tourist-post-daily:{ip}:{yyyyMMdd}` trong `IMemoryCache` giới hạn tối đa **5 bài / IP / ngày**; vượt giới hạn trả thông báo rõ ràng hoặc HTTP `429`.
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
| Khách gửi bài review / Admin duyệt hoặc từ chối bài | `Information` | PlaceId, OwnerType, ApprovalStatus, AdminId (khi duyệt/từ chối), IP khách (khi gửi) |
| Khách tạo yêu cầu donate / Admin xác nhận donate | `Information` | RequestId, PlaceId, Amount, BoostDays, BoostUntil mới, AdminId (khi xác nhận) |
| Vượt giới hạn chống spam gửi bài / rate limit donate | `Warning` | IP, endpoint, lý do bị chặn (429 / daily limit) |
| Upload ảnh bị từ chối | `Warning` | AdminId hoặc IP khách, tên tệp gốc (đã cắt ngắn), lý do (extension/MIME/magic bytes/size) |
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
