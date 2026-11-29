# 05. Kế Hoạch Thực Hiện 8 Tuần (Đồ Án Cá Nhân)

Tài liệu lập lộ trình **8 tuần** cho **1 sinh viên** thực hiện trọn vẹn đồ án *Website giới thiệu du lịch Nha Trang bằng ASP.NET MVC* theo chuẩn đầu ra **CLO1 – CLO4**, kèm phân công rõ ràng giữa các harness/model, nhánh Git, Pull Request dự kiến, sản phẩm kiểm chứng được (deliverable) và kiểm thử cần chạy mỗi tuần.

---

## 1. Quy ước phân công thực hiện (đã chốt)

| Ký hiệu trong bảng | Harness / Model | Phạm vi trách nhiệm |
|---|---|---|
| **AGY / Opus 5.5** | AGY dùng model **Opus 5.5** | Lập kế hoạch, khung tài liệu phân tích – thiết kế, báo cáo, **review toàn bộ mọi PR trước khi merge** |
| **AGY / Neon** | AGY dùng model **Neon** | Coding chuyên sâu: khởi tạo kiến trúc MVC, EF Core + SQL Server Migrations, Authentication/Authorization, bảo mật (BCrypt, CSRF, Upload validation), logic tìm kiếm/phân trang phức tạp, Automated Tests |
| **OpenCode 2 / DeepSeek** | OpenCode 2 dùng model **DeepSeek V4.1 Flash 1017** | Coding nhẹ: CRUD đơn giản, Razor View, Form, CSS Bootstrap 5 responsive, Seed Data (12–15 địa điểm Nha Trang) |

> **Quy tắc bắt buộc**: Mọi PR code (dù viết bởi `AGY / Neon` hay `OpenCode 2 / DeepSeek`) đều phải được **AGY / Opus 5.5 review kỹ** theo checklist tại [docs/07-quy-trinh-lam-viec-va-review.md](07-quy-trinh-lam-viec-va-review.md) trước khi sinh viên merge vào `main`. Cuối mỗi tuần, sinh viên cập nhật **báo cáo tiến độ tuần** (CLO4).

---

## 2. Tổng quan lộ trình 8 tuần

```mermaid
gantt
    title Lộ trình 8 tuần - Website Du Lịch Nha Trang (ASP.NET MVC)
    dateFormat  YYYY-MM-DD
    axisFormat  Tuần %W
    section Nền tảng và CSDL
    Tuần 1 - Tài liệu, khởi tạo MVC, CSDL 3 bảng, BCrypt, Seed :w1, 2026-01-05, 7d
    section Xác thực và Công khai
    Tuần 2 - Cookie Auth và phân quyền Admin :w2, after w1, 7d
    Tuần 3 - Giao diện công khai và phân trang cơ bản :w3, after w2, 7d
    Tuần 4 - Tìm kiếm, lọc nâng cao và tối ưu Mobile :w4, after w3, 7d
    section Quản trị và Bảo mật
    Tuần 5 - Admin Dashboard và CRUD Categories :w5, after w4, 7d
    Tuần 6 - Admin CRUD Places và upload ảnh bảo mật :w6, after w5, 7d
    section Kiểm thử và Bảo vệ
    Tuần 7 - Kiểm thử toàn diện TC-01 đến TC-28 và sửa lỗi :w7, after w6, 7d
    Tuần 8 - Báo cáo, slide, hướng dẫn và tập demo phản biện :w8, after w7, 7d
```

---

## 3. Kế hoạch chi tiết từng tuần

### Tuần 1: Hoàn thiện khung tài liệu, khởi tạo Solution MVC, CSDL 3 bảng & Seed Data
- **Mục tiêu**: Khóa thiết kế (CLO1, CLO2), tạo dự án ASP.NET Core 8.0 MVC chạy được trên máy, tạo đủ 3 bảng SQL Server qua EF Core Migration và nạp dữ liệu mẫu Nha Trang.
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 1.1. Hoàn thiện bộ tài liệu phân tích – thiết kế & GitHub templates *(PR hiện tại)* | **AGY / Opus 5.5** | Sinh viên + **AGY / Opus 5.5** | `ao/clo-docs/plan` *(hoặc `docs/plan`)* | `PR #1`: `docs(plan): initialize project documentation and 8-week plan` |
| 1.2. Khởi tạo solution `NhaTrangTravel.sln`, project `NhaTrangTravel.Web` (ASP.NET Core 8 MVC), `NhaTrangTravel.Tests` (xUnit), cấu hình cấu trúc thư mục MVC + Area `Admin` + Security headers cơ bản | **AGY / Neon** | **AGY / Opus 5.5** | `feat/init-mvc-solution` | `PR #2`: `feat(core): scaffold ASP.NET Core 8 MVC solution and test project` |
| 1.3. Xây dựng Entities (`User`, `Category`, `Place`), `ApplicationDbContext` với Fluent API (constraints, `NVARCHAR`, `UNIQUE`, FK `Restrict`, indexes), tạo Initial Migration SQL Server; **đồng thời** thêm package `BCrypt.Net-Next`, `IPasswordHashService` / `BcryptPasswordHashService` (work factor 12) + đăng ký DI và unit test hash/verify | **AGY / Neon** | **AGY / Opus 5.5** | `feat/efcore-schema-migrations` | `PR #3`: `feat(db): add 3-table SQL Server schema, EF Core initial migration, and BCrypt hash service` |
| 1.4. Viết `DbSeeder` tạo tài khoản mẫu (`admin`, `user01`) — **gọi `IPasswordHashService` có sẵn từ PR #3** (không seed plaintext), 5 danh mục và 12+ địa điểm du lịch Nha Trang kèm ảnh mẫu cục bộ. *Phụ thuộc: merge sau PR #3.* | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/seed-nhatrang-data` | `PR #4`: `feat(seed): add sample Nha Trang categories, places, and accounts` |

> **Thứ tự phụ thuộc Tuần 1**: PR #1 → PR #2 → PR #3 (schema + BCrypt) → PR #4 (seed). Mỗi PR tạo nhánh từ `main` sau khi PR trước đã merge.

- **Deliverable kiểm chứng được**:
  - `dotnet build` thành công không cảnh báo lỗi; chạy `dotnet ef database update` sinh đúng 3 bảng `Users`, `Categories`, `Places` trên SQL Server kèm dữ liệu mẫu.
  - Báo cáo tuần 1 (CLO4).
- **Test cần chạy**:
  - Kiểm tra build & migration trên SQL Server LocalDB/Express.
  - Smoke test `dotnet test` xác nhận DbContext tạo bảng và seed không trùng lặp khi chạy lại (idempotent).

---

### Tuần 2: Xác thực (Cookie Auth + BCrypt) và Phân quyền (`Admin` / `User`)
- **Mục tiêu**: Hoàn thiện luồng đăng nhập, đăng ký, đăng xuất và khung bảo vệ khu vực `/Admin/*` (đáp ứng ràng buộc cốt lõi CLO1 & CLO3).
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 2.1. Cài đặt `AuthService` (dùng lại `IPasswordHashService` từ PR #3), cấu hình Cookie Authentication (`HttpOnly`, `SameSite=Lax`), `AccountController`, `AdminBaseController` (`[Authorize(Roles="Admin")]`) và Anti-Forgery toàn cục | **AGY / Neon** | **AGY / Opus 5.5** | `feat/auth-rbac-security` | `PR #5`: `feat(auth): implement Cookie authentication, login throttling, and Admin RBAC` |
| 2.2. Xây dựng giao diện Razor View `Login.cshtml`, `Register.cshtml`, `AccessDenied.cshtml` và thanh trạng thái đăng nhập/đăng xuất trên `_Layout.cshtml` | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/auth-views-ui` | `PR #6`: `feat(ui): add responsive Login, Register, and AccessDenied views` |

- **Deliverable kiểm chứng được**:
  - Đăng nhập `admin` vào được `/Admin/Dashboard` (placeholder); đăng nhập `user01` vào `/Admin/*` bị chặn trả về HTTP 403 `AccessDenied`; chưa đăng nhập bị chuyển hướng về `/Account/Login`.
  - Mật khẩu trong bảng `Users` trên SQL Server lưu ở dạng BCrypt (`$2a$12$...`).
  - Báo cáo tuần 2.
- **Test cần chạy**:
  - Unit/Integration test tự động cho `AuthService`, khóa tạm khi đăng nhập sai nhiều lần và route `/Admin`.
  - Chạy thủ công test case **TC-01, TC-02, TC-03, TC-04, TC-05, TC-19, TC-20, TC-22, TC-26**.

---

### Tuần 3: Giao diện công khai – Trang chủ, Danh sách & Chi tiết địa điểm
- **Mục tiêu**: Hoàn thiện trải nghiệm xem địa điểm du lịch Nha Trang cho khách truy cập (UC-01, UC-02, UC-03), **bao gồm phân trang cơ bản và lọc theo loại** để TC-07 kiểm chứng được ngay trong tuần này. *(Quyết định B3b: giữ TC-07 ở Tuần 3 và đưa phân trang cơ bản vào PR #7/#8; Tuần 4 chỉ còn tìm kiếm kết hợp lọc nâng cao + polish mobile.)*
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 3.1. Cài đặt `PlaceService` (truy vấn trang chủ, danh sách, chi tiết, tăng `ViewCount`, gợi ý địa điểm liên quan), mô hình **`PagedResult<T>` + phân trang cơ bản** và lọc theo `categoryId`, `HomeController` và `PlacesController` | **AGY / Neon** | **AGY / Opus 5.5** | `feat/public-places-backend` | `PR #7`: `feat(places): implement public place queries, basic pagination, and controllers` |
| 3.2. Thiết kế giao diện Bootstrap 5 (`_Layout.cshtml`, `site.css`, `Home/Index.cshtml`, `Places/Index.cshtml`, `Places/Details.cshtml`, `NotFound.cshtml`) và **partial `_Pagination.cshtml` cơ bản** | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/public-views-ui` | `PR #8`: `feat(ui): build public home, place list with pagination, and detail views` |

- **Deliverable kiểm chứng được**:
  - Người dùng xem được trang chủ, danh sách địa điểm, chi tiết địa điểm kèm ảnh, giá vé, giờ mở cửa, địa điểm cùng loại; ID không tồn tại trả về trang 404 thân thiện.
  - Báo cáo tuần 3.
- **Test cần chạy**:
  - Unit test `PlaceService` (lọc chỉ lấy `IsPublished = true`, xử lý ID không tồn tại).
  - Chạy thủ công **TC-06, TC-07, TC-08, TC-09**.

---

### Tuần 4: Tìm kiếm, lọc theo loại, phân trang & tối ưu Responsive Mobile
- **Mục tiêu**: Hoàn thiện chức năng tìm kiếm từ khóa tiếng Việt kết hợp lọc danh mục, phân trang (UC-04) và đảm bảo trải nghiệm mượt trên màn hình điện thoại (CLO1).
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 4.1. Hoàn thiện logic tìm kiếm tiếng Việt (`keyword` kết hợp `categoryId`), tái sử dụng `PagedResult<T>` từ Tuần 3, chuẩn hóa tham số trang và giữ trạng thái query string khi chuyển trang | **AGY / Neon** | **AGY / Opus 5.5** | `feat/search-filter-advanced` | `PR #9`: `feat(search): implement keyword search combined with category filter` |
| 4.2. Nâng cấp `_Pagination.cshtml` (giữ query string), thanh tìm kiếm/lọc, trạng thái rỗng (empty state) và tinh chỉnh CSS responsive trên mobile `375px` & tablet `768px` | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/mobile-responsive-polish` | `PR #10`: `style(ui): polish search bar, pagination, and mobile responsiveness` |

- **Deliverable kiểm chứng được**:
  - Tìm kiếm từ khóa có kết quả / không có kết quả hoạt động chính xác; chuyển trang giữ nguyên từ khóa & danh mục; giao diện không vỡ khung trên Chrome DevTools mobile (`375x667`).
  - Báo cáo tuần 4.
- **Test cần chạy**:
  - Unit/Integration test tìm kiếm (từ khóa khớp, không khớp, rỗng, ký tự đặc biệt).
  - Chạy thủ công **TC-06 (mobile), TC-10, TC-11, TC-12**.

---

### Tuần 5: Khu vực Quản trị – Admin Dashboard & CRUD Danh mục (`Categories`)
- **Mục tiêu**: Hoàn thiện khung giao diện quản trị `_AdminLayout`, trang thống kê Dashboard (UC-08) và quản lý danh mục `Categories` (UC-09).
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 5.1. Xây dựng `VietnameseSlugService`, `CategoryService`, `Admin/DashboardController` và `Admin/CategoriesController` (kiểm tra trùng tên/slug, chặn xóa danh mục còn địa điểm) | **AGY / Neon** | **AGY / Opus 5.5** | `feat/admin-dashboard-categories` | `PR #11`: `feat(admin): implement dashboard stats and Category CRUD logic` |
| 5.2. Thiết kế `_AdminLayout.cshtml` (responsive sidebar), Views Dashboard và bộ View CRUD `Categories` (`Index`, `Create`, `Edit`, `Delete`) kèm Toast thông báo | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/admin-categories-views` | `PR #12`: `feat(ui): build Admin layout, dashboard, and category CRUD views` |

- **Deliverable kiểm chứng được**:
  - Admin xem được số liệu thống kê thực tế, thêm/sửa/xóa danh mục; hệ thống chặn xóa danh mục đang có địa điểm kèm thông báo tiếng Việt dễ hiểu.
  - Báo cáo tuần 5.
- **Test cần chạy**:
  - Unit test `VietnameseSlugService` và `CategoryService` (trùng tên, chặn xóa khi có `Places`).
  - Chạy thủ công **TC-18, TC-19, TC-20, TC-25**.

---

### Tuần 6: Khu vực Quản trị – CRUD Địa điểm (`Places`) & Upload hình ảnh bảo mật
- **Mục tiêu**: Hoàn thiện toàn bộ nghiệp vụ thêm/sửa/xóa địa điểm du lịch kèm upload ảnh an toàn (UC-10, UC-11, UC-12).
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 6.1. Xây dựng `LocalFileUploadService` (kiểm tra extension, MIME, magic bytes, giới hạn 5MB, đặt tên GUID, dọn ảnh cũ) và `Admin/PlacesController` (`Index`, `Create`, `Edit`, `Delete`) | **AGY / Neon** | **AGY / Opus 5.5** | `feat/admin-places-upload` | `PR #13`: `feat(admin): implement Place CRUD with secure image upload validation` |
| 6.2. Xây dựng bộ Razor View CRUD `Places` (`Index` có lọc/tìm kiếm admin, `Create`, `Edit` có preview ảnh, `Delete` xác nhận xóa) | **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `feat/admin-places-views` | `PR #14`: `feat(ui): build Admin place management views with image preview` |

- **Deliverable kiểm chứng được**:
  - Admin thêm, sửa (đổi ảnh hoặc giữ ảnh cũ), xóa địa điểm thành công; upload file `.exe`/`.txt`/file giả đuôi hoặc > 5MB bị chặn ngay với lỗi rõ ràng; thay đổi phản ánh tức thì trên trang công khai.
  - Báo cáo tuần 6.
- **Test cần chạy**:
  - Unit test `LocalFileUploadService` (magic bytes JPG/PNG/WebP, reject `.exe`, reject >5MB).
  - Chạy thủ công **TC-13, TC-14, TC-15, TC-16, TC-17, TC-21, TC-27, TC-28**.

---

### Tuần 7: Kiểm thử toàn diện (Positive, Negative, Security) & Sửa lỗi sau kiểm thử
- **Mục tiêu**: Hoàn thiện bộ kiểm thử tự động, thực thi đủ **28 Test Case** (CLO3), ghi nhận bug qua GitHub Issues, sửa triệt để và re-test đạt 100% Pass.
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 7.1. Viết Integration Tests bằng `WebApplicationFactory` cho phân quyền (`/Admin` trả 302/403), CSRF token, validation và CRUD | **AGY / Neon** | **AGY / Opus 5.5** | `test/integration-security-suite` | `PR #15`: `test(security): add integration tests for RBAC, CSRF, and CRUD flows` |
| 7.2. Thực thi toàn bộ bảng test case `TC-01..TC-28`, tạo GitHub Issue cho từng lỗi phát hiện và lập báo cáo kết quả kiểm thử lần 1 | Sinh viên + **AGY / Opus 5.5** | **AGY / Opus 5.5** | `docs/test-execution-report` | `PR #16`: `docs(testing): record test execution results and defect log` |
| 7.3. Sửa lỗi phát hiện sau kiểm thử (logic/bảo mật do `AGY / Neon`; lỗi UI/CSS/validation message do `OpenCode 2 / DeepSeek`) và chạy kiểm thử hồi quy | **AGY / Neon** + **OpenCode 2 / DeepSeek** | **AGY / Opus 5.5** | `fix/post-testing-defects` | `PR #17`: `fix(all): resolve defects found during week 7 QA testing` |

- **Deliverable kiểm chứng được**:
  - `dotnet test` Pass 100%; 28/28 Test Case trong `docs/06-ke-hoach-kiem-thu.md` đạt `Pass` sau khi sửa lỗi; có minh chứng các lỗi đã phát hiện & khắc phục (CLO3).
  - Báo cáo tuần 7.
- **Test cần chạy**:
  - Toàn bộ automated test suite (`dotnet test`) + toàn bộ 28 kịch bản thủ công **TC-01..TC-28** trên cả Desktop và Mobile viewport.

---

### Tuần 8: Hoàn thiện hướng dẫn cài đặt, Báo cáo đồ án, Slide & Tập Demo phản biện
- **Mục tiêu**: Đóng gói toàn bộ sản phẩm nộp (website chạy được, mã nguồn sạch, báo cáo phân tích – thiết kế – kiểm thử, slide thuyết trình) và chuẩn bị vững kiến thức phản biện CLO4.
- **Đầu việc, phân công & PR dự kiến**:

| Đầu việc | Người/Model thực hiện | Review | Nhánh Git | PR dự kiến |
|---|---|---|---|---|
| 8.1. Cập nhật `README.md` (hướng dẫn cài đặt & sử dụng thực tế, ảnh chụp màn hình), dọn dẹp mã nguồn và kiểm tra chạy sạch trên một máy/CSDL mới | **OpenCode 2 / DeepSeek** (cập nhật UI/hướng dẫn) + **AGY / Opus 5.5** (kiểm định) | **AGY / Opus 5.5** | `docs/final-guide-and-polish` | `PR #18`: `docs(final): update installation guide, user manual, and screenshots` |
| 8.2. Tổng hợp Báo cáo đồ án (Phân tích, Thiết kế MVC/CSDL/Use Case, Kết quả kiểm thử, Tổng hợp báo cáo 8 tuần) + Outline Slide thuyết trình + Bộ câu hỏi Q&A phản biện | **AGY / Opus 5.5** + Sinh viên | **AGY / Opus 5.5** | `docs/report-and-slides` | `PR #19`: `docs(defense): add final report outline, slide deck content, and defense Q&A` |
| 8.3. Diễn tập Demo 10–15 phút (kịch bản: khách xem & tìm kiếm → mobile view → user thường bị chặn `/Admin` → admin đăng nhập & CRUD địa điểm + kiểm tra hash BCrypt trong SQL Server) | Sinh viên | **AGY / Opus 5.5** | *(Không sửa code trừ hotfix)* | Tạo Git Tag `v1.0.0-final` sau khi đóng băng |

- **Deliverable kiểm chứng được (sản phẩm nộp đầy đủ)**:
  1. Website ASP.NET MVC chạy ổn định cục bộ + SQL Server 3 bảng + dữ liệu mẫu.
  2. Mã nguồn sạch trên GitHub (`main` + lịch sử PR được review đầy đủ + tag `v1.0.0-final`).
  3. Báo cáo đồ án (Phân tích – Thiết kế – Kiểm thử – Nhật ký 8 tuần).
  4. Slide thuyết trình + kịch bản demo & bảng chuẩn bị câu hỏi phản biện về **MVC, CSDL 3 bảng, BCrypt & Phân quyền**.
- **Test cần chạy**:
  - Clean-install dry run: xóa CSDL cũ, chạy lại `dotnet ef database update` và `dotnet run`, chạy nhanh 6 luồng demo chính trước giờ bảo vệ.

---

## 4. Định dạng Báo cáo tiến độ hàng tuần (CLO4)

Cuối mỗi tuần (Chủ nhật), sinh viên ghi nhận ngắn gọn 5 mục sau vào nhật ký tuần (có thể lưu trong GitHub Milestone/Issue hoặc tệp tổng hợp tuần ở Tuần 8):
1. **Công việc đã hoàn thành** (gắn link các PR đã merge).
2. **Kết quả kiểm thử tuần** (số test pass/fail, ảnh chụp hoặc log `dotnet test`).
3. **Vấn đề gặp phải & cách khắc phục**.
4. **Đánh giá tiến độ so với kế hoạch** (Đúng hạn / Trễ hạn + lý do).
5. **Kế hoạch tuần kế tiếp**.
