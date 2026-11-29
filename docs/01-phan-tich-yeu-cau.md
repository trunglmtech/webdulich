# 01. Phân Tích Yêu Cầu Hệ Thống

Tài liệu đặc tả phạm vi bài toán, tác nhân sử dụng (Actors), yêu cầu chức năng (FR), yêu cầu phi chức năng (NFR), danh mục Use Case và ma trận truy vết giữa chuẩn đầu ra môn học (**CLO1 – CLO4**), Use Case và Test Case cho đồ án **Website giới thiệu du lịch Nha Trang bằng ASP.NET MVC**.

---

## 1. Bối cảnh & Phạm vi hệ thống

### 1.1. Mục tiêu
Xây dựng ứng dụng web giới thiệu các địa điểm du lịch nổi bật tại thành phố biển Nha Trang (Khánh Hòa) và cung cấp trang quản trị cho phép quản trị viên cập nhật dữ liệu địa điểm, phân loại và hình ảnh trực quan, an toàn.

### 1.2. Đầu vào – Đầu ra – Ràng buộc (CLO1)
- **Đầu vào (Inputs)**:
  - Thông tin địa điểm du lịch: tên địa điểm, mô tả ngắn, mô tả chi tiết, hình ảnh, loại địa điểm, địa chỉ, giờ mở cửa, giá vé tham khảo.
  - Từ khóa tìm kiếm và bộ lọc theo loại địa điểm.
  - Thông tin tài khoản đăng nhập (`Username` / `Email`, `Password`) và đăng ký.
- **Đầu ra (Outputs)**:
  - Trang chủ giới thiệu tổng quan và địa điểm nổi bật.
  - Trang danh sách địa điểm có phân trang và lọc theo loại hình.
  - Trang chi tiết địa điểm đầy đủ nội dung và hình ảnh.
  - Trang kết quả tìm kiếm (hiển thị kết quả khớp hoặc thông báo không tìm thấy).
  - Khu vực quản trị (`/Admin`) cho phép xem thống kê và quản lý danh mục, địa điểm.
- **Ràng buộc nghiệp vụ & kỹ thuật**:
  - Chỉ tài khoản có vai trò `Admin` mới được thêm, sửa, xóa địa điểm và danh mục.
  - Mọi dữ liệu nhập từ form phải được kiểm tra hợp lệ ở cả phía trình duyệt (client-side) và máy chủ (server-side).
  - Mật khẩu người dùng bắt buộc phải được băm (hash) an toàn trước khi lưu vào SQL Server, tuyệt đối không lưu văn bản thuần (plaintext).
  - Giao diện đáp ứng (responsive), hiển thị và thao tác tốt trên màn hình điện thoại di động.

### 1.3. Ngoài phạm vi (Out of Scope)
Để tập trung đúng yêu cầu đồ án cá nhân 8 tuần và đảm bảo chất lượng kiểm thử, các tính năng sau **không nằm trong phạm vi**:
- Đặt tour trực tuyến, thanh toán điện tử, giỏ hàng.
- Bình luận, đánh giá sao (review/rating) hoặc mạng xã hội người dùng.
- Tích hợp bản đồ thời gian thực có tính phí API.

---

## 2. Tác nhân hệ thống (Actors)

| Mã Actor | Tên tác nhân | Mô tả vai trò | Quyền hạn chính |
|---|---|---|---|
| **ACT-01** | **Khách truy cập (Guest)** | Người dùng Internet chưa đăng nhập | Xem trang chủ, danh sách địa điểm, chi tiết địa điểm, tìm kiếm/lọc, đăng ký tài khoản, đăng nhập |
| **ACT-02** | **Người dùng thường (User)** | Tài khoản đã đăng nhập có `Role = 'User'` | Toàn bộ quyền của `Guest`, cộng thêm đăng xuất; **bị từ chối** khi truy cập `/Admin/*` (HTTP 403) |
| **ACT-03** | **Quản trị viên (Admin)** | Tài khoản đã đăng nhập có `Role = 'Admin'` | Toàn bộ quyền xem công khai + truy cập `/Admin/*` để xem dashboard và CRUD `Categories`, `Places` |

> **Lý do giữ Actor `User` thường**: Phục vụ kiểm thử phân quyền thực tế (CLO1, CLO3, CLO4) — chứng minh hệ thống phân biệt rõ **chưa đăng nhập (401/302 → Login)** và **đã đăng nhập nhưng không có quyền Admin (403 → AccessDenied)**.

---

## 3. Yêu cầu chức năng (Functional Requirements – FR)

| Mã FR | Nhóm | Mô tả yêu cầu chức năng | Tác nhân | Độ ưu tiên |
|---|---|---|---|---|
| **FR-01** | Công khai | Hiển thị trang chủ gồm banner giới thiệu Nha Trang, danh mục nổi bật và danh sách địa điểm nổi bật (`IsFeatured = true`, `IsPublished = true`). | Guest, User, Admin | Bắt buộc |
| **FR-02** | Công khai | Hiển thị danh sách địa điểm du lịch công khai có phân trang (mặc định 6–9 địa điểm/trang) và lọc theo `CategoryId`. | Guest, User, Admin | Bắt buộc |
| **FR-03** | Công khai | Hiển thị trang chi tiết địa điểm gồm tên, loại địa điểm, ảnh, địa chỉ, giờ mở cửa, giá vé, mô tả chi tiết, lượt xem và danh sách địa điểm cùng loại. Trả về trang `404` nếu ID/slug không tồn tại hoặc chưa xuất bản. | Guest, User, Admin | Bắt buộc |
| **FR-04** | Công khai | Tìm kiếm địa điểm theo từ khóa (khớp trên tên, mô tả ngắn, địa chỉ) và tùy chọn lọc kết hợp theo loại địa điểm. Hiển thị thông báo rõ ràng khi không có kết quả. | Guest, User, Admin | Bắt buộc |
| **FR-05** | Tài khoản | Cho phép đăng ký tài khoản mới (kiểm tra trùng `Username`/`Email`, độ dài mật khẩu tối thiểu 6 ký tự, mặc định `Role = 'User'`, hash mật khẩu bằng BCrypt). | Guest | Nên có |
| **FR-06** | Tài khoản | Cho phép đăng nhập bằng `Username` (hoặc `Email`) và mật khẩu; tạo Cookie xác thực chứa Claims (`UserId`, `Username`, `FullName`, `Role`); hỗ trợ `ReturnUrl` cục bộ an toàn. | Guest | Bắt buộc |
| **FR-07** | Tài khoản | Cho phép đăng xuất (xóa Cookie xác thực và chuyển hướng về trang chủ) thông qua HTTP POST có Anti-Forgery Token. | User, Admin | Bắt buộc |
| **FR-08** | Quản trị | Trang Dashboard `/Admin` hiển thị thống kê tổng số địa điểm, số danh mục, số địa điểm nổi bật và danh sách địa điểm mới cập nhật. | Admin | Bắt buộc |
| **FR-09** | Quản trị | Quản lý danh mục loại địa điểm (`Categories`): xem danh sách, thêm mới, chỉnh sửa, xóa. Không cho phép trùng tên/slug và không cho phép xóa danh mục đang có địa điểm liên kết. | Admin | Bắt buộc |
| **FR-10** | Quản trị | Thêm mới địa điểm du lịch (`Places`) kèm upload hình ảnh đại diện (`.jpg`, `.jpeg`, `.png`, `.webp`, tối đa 5MB), kiểm tra đầy đủ dữ liệu đầu vào trước khi lưu. | Admin | Bắt buộc |
| **FR-11** | Quản trị | Chỉnh sửa thông tin địa điểm du lịch: cho phép cập nhật nội dung, đổi loại địa điểm, thay ảnh mới hoặc giữ ảnh cũ, bật/tắt `IsFeatured` và `IsPublished`. | Admin | Bắt buộc |
| **FR-12** | Quản trị | Xóa địa điểm du lịch có bước xác nhận trước khi thực hiện (POST + Anti-Forgery Token) và xóa tệp ảnh upload cục bộ tương ứng nếu có. | Admin | Bắt buộc |

---

## 4. Yêu cầu phi chức năng (Non-Functional Requirements – NFR)

| Mã NFR | Tiêu chí | Yêu cầu cụ thể & cách kiểm chứng | Liên kết CLO |
|---|---|---|---|
| **NFR-01** | **Phân quyền (Authorization)** | Toàn bộ route `/Admin/*` chỉ cho phép `Admin`. Chưa đăng nhập → chuyển hướng `/Account/Login`; vai trò `User` → trả về HTTP 403 `/Account/AccessDenied`. | CLO1, CLO3, CLO4 |
| **NFR-02** | **Bảo vệ mật khẩu** | Mật khẩu băm bằng **BCrypt** (work factor ≥ 12) với salt ngẫu nhiên; kiểm tra trực tiếp trong bảng `Users` trên SQL Server không thấy mật khẩu gốc. | CLO1, CLO3 |
| **NFR-03** | **Chống tấn công web cơ bản** | Chống CSRF (Anti-Forgery Token trên mọi form POST), chống XSS (Razor HTML-encode mặc định), chống SQL Injection (EF Core LINQ tham số hóa), kiểm soát upload ảnh (extension, MIME, magic bytes, dung lượng ≤ 5MB, đổi tên GUID). | CLO1, CLO3 |
| **NFR-04** | **Kiểm tra dữ liệu đầu vào** | Mọi form sử dụng ViewModel kèm DataAnnotations (`[Required]`, `[StringLength]`, `[EmailAddress]`) và kiểm tra `ModelState.IsValid` ở Controller; hiển thị thông báo lỗi rõ ràng bằng tiếng Việt. | CLO1, CLO3 |
| **NFR-05** | **Giao diện Responsive** | Hiển thị chuẩn, không vỡ bố cục, không cuộn ngang trên màn hình mobile `375px` (iPhone SE), tablet `768px` và desktop `1280px+` (Bootstrap 5). | CLO1, CLO2 |
| **NFR-06** | **Hỗ trợ tiếng Việt Unicode** | Toàn bộ cột văn bản trong SQL Server dùng `NVARCHAR`, giao diện UTF-8, tìm kiếm và hiển thị dấu tiếng Việt chính xác. | CLO1, CLO2 |
| **NFR-07** | **Hiệu năng cơ bản** | Trang danh sách có phân trang và dùng `AsNoTracking()` cho truy vấn chỉ đọc; thời gian phản hồi cục bộ < 500ms với dữ liệu mẫu (15–50 địa điểm). | CLO3 |
| **NFR-08** | **Khả năng bảo trì & cài đặt** | Tổ chức rõ ràng theo MVC (Controller/View/Model/Service/Data), có EF Core Migrations + Seed Data giúp cài mới và chạy trong < 5 phút theo hướng dẫn ở `README.md`. | CLO2, CLO3, CLO4 |
| **NFR-09** | **Chống brute-force & ghi log** | Đăng nhập sai 5 lần liên tiếp → khóa tạm 15 phút (lưu trong bộ nhớ đệm, không thêm bảng) kết hợp ASP.NET Core RateLimiter cho `POST /Account/Login`; ghi `ILogger` cho đăng nhập thất bại và thao tác Admin nhạy cảm (tạo/sửa/xóa), không log mật khẩu. | CLO1, CLO3 |

---

## 5. Danh sách Use Case tổng hợp

| Mã UC | Tên Use Case | Tác nhân | FR liên quan |
|---|---|---|---|
| **UC-01** | Xem trang chủ & địa điểm nổi bật | Guest, User, Admin | FR-01 |
| **UC-02** | Xem danh sách địa điểm & lọc theo loại | Guest, User, Admin | FR-02 |
| **UC-03** | Xem chi tiết địa điểm du lịch | Guest, User, Admin | FR-03 |
| **UC-04** | Tìm kiếm địa điểm du lịch | Guest, User, Admin | FR-04 |
| **UC-05** | Đăng ký tài khoản người dùng | Guest | FR-05 |
| **UC-06** | Đăng nhập hệ thống | Guest | FR-06 |
| **UC-07** | Đăng xuất hệ thống | User, Admin | FR-07 |
| **UC-08** | Xem bảng điều khiển quản trị (Dashboard) | Admin | FR-08 |
| **UC-09** | Quản lý danh mục loại địa điểm (CRUD Categories) | Admin | FR-09 |
| **UC-10** | Thêm mới địa điểm du lịch (kèm upload ảnh) | Admin | FR-10 |
| **UC-11** | Chỉnh sửa địa điểm du lịch | Admin | FR-11 |
| **UC-12** | Xóa địa điểm du lịch | Admin | FR-12 |

*(Chi tiết luồng chính, luồng thay thế, tiền/hậu điều kiện và sơ đồ Mermaid được trình bày tại [docs/04-use-case.md](04-use-case.md).)*

---

## 6. Ma trận truy vết (CLO ↔ Yêu cầu ↔ Use Case ↔ Test Case)
## 6. Ma trận truy vết (CLO ↔ Yêu cầu ↔ Use Case ↔ Test Case)

> Tổng số test case: **28** (`TC-01..TC-28`, cập nhật từ 24 → 28 sau review PR #1).

| Chuẩn đầu ra (CLO) | Nội dung cốt lõi cần chứng minh | FR / NFR liên quan | Use Case | Test Case kiểm chứng | Tài liệu / Minh chứng |
|---|---|---|---|---|---|
| **CLO1** | Website giới thiệu địa điểm + quản trị; dữ liệu nhập hợp lệ; chỉ Admin CRUD; mật khẩu được bảo vệ; dùng tốt trên điện thoại | FR-01..FR-12; NFR-01 (phân quyền), NFR-02 (bảo vệ mật khẩu), NFR-04 (validation), NFR-05 (responsive), NFR-06 (Unicode) | UC-01..UC-12 | Xem/tìm: TC-06..TC-11; Validation: TC-04, TC-14, TC-28; Chỉ Admin: TC-19, TC-20; Mật khẩu: TC-22; Mobile: TC-06 | `docs/01`, `docs/03`, `docs/06`, giao diện responsive thực tế |
| **CLO2** | Mô hình MVC; CSDL 3 bảng `Users`, `Categories`, `Places` trên SQL Server; sơ đồ Use Case, ERD; giao diện trang chủ, chi tiết, tìm kiếm, quản trị | FR-01..FR-04, FR-08..FR-12; NFR-06 (Unicode), NFR-08 (bảo trì/cài đặt) | UC-01..UC-04, UC-08..UC-12 | TC-06..TC-10, TC-13, TC-16..TC-18, TC-25 | `docs/02` (ERD), `docs/03` (MVC), `docs/04` (Use Case), Migrations SQL Server |
| **CLO3** | Cài đặt chạy được trên máy; test case cho đăng nhập, xem, tìm kiếm, thêm/sửa/xóa, dữ liệu nhập sai, truy cập trái phép; sửa lỗi sau kiểm thử; hướng dẫn cài đặt & sử dụng | NFR-01..NFR-09 | UC-01..UC-12 | Toàn bộ TC-01..TC-28. Bảo mật web: TC-12, TC-15, TC-21, TC-23, TC-24, TC-26, TC-27 (NFR-03, NFR-09) | `docs/06-ke-hoach-kiem-thu.md`, `README.md`, nhật ký sửa lỗi (Issue/PR) |
| **CLO4** | Git/GitHub; báo cáo hàng tuần; tự phân chia công việc theo tuần; demo + phản biện MVC, CSDL, phân quyền | NFR-01 (phân quyền), NFR-02 (mật khẩu), NFR-08 (bảo trì) | Toàn bộ (demo UC-03, UC-04, UC-06, UC-10, UC-12) | Demo: TC-01, TC-10, TC-19, TC-20, TC-22; minh chứng: lịch sử commit/PR, kết quả review & test run | `docs/05`, `docs/07`, GitHub PRs, slide & báo cáo |

### Truy vết chi tiết theo từng Use Case ↔ FR/NFR ↔ Test Case

| Use Case | FR | NFR | Test Case liên quan (xem [docs/06-ke-hoach-kiem-thu.md](06-ke-hoach-kiem-thu.md)) |
|---|---|---|---|
| UC-01 (Xem trang chủ) | FR-01 | NFR-05, NFR-06, NFR-07 | TC-06 (trang chủ & responsive mobile) |
| UC-02 (Danh sách & phân trang) | FR-02 | NFR-05, NFR-07 | TC-07 (lọc loại & phân trang) |
| UC-03 (Xem chi tiết) | FR-03 | NFR-03 (XSS) | TC-08 (chi tiết hợp lệ), TC-09 (404), TC-24 (Stored XSS hiển thị đã encode) |
| UC-04 (Tìm kiếm) | FR-04 | NFR-03, NFR-06 | TC-10 (có kết quả), TC-11 (không kết quả), TC-12 (XSS/SQLi ô tìm kiếm) |
| UC-05 (Đăng ký) | FR-05 | NFR-02, NFR-04 | TC-05 (hợp lệ & trùng username/email), TC-22 (hash BCrypt) |
| UC-06 (Đăng nhập) | FR-06 | NFR-02, NFR-03, NFR-09 | TC-01, TC-02, TC-03, TC-04, TC-23 (SQLi login), TC-26 (Open Redirect & khóa tạm) |
| UC-07 (Đăng xuất) | FR-07 | NFR-03 (CSRF) | TC-02 (đăng xuất xóa cookie) |
| UC-08 (Dashboard Admin) | FR-08 | NFR-01 | TC-25 (số liệu đúng), TC-19 (chưa login), TC-20 (User thường) |
| UC-09 (Quản lý Categories) | FR-09 | NFR-01, NFR-04 | TC-18 (CRUD, trùng tên, chặn xóa) |
| UC-10 (Thêm địa điểm) | FR-10 | NFR-01, NFR-03, NFR-04 | TC-13, TC-14 (nhập sai), TC-15 (upload sai/>5MB), TC-21 (thiếu CSRF), TC-24 (XSS), TC-27 (Overposting) |
| UC-11 (Sửa địa điểm) | FR-11 | NFR-03, NFR-04 | TC-16 (sửa hợp lệ), TC-28 (sửa dữ liệu sai không ghi đè) |
| UC-12 (Xóa địa điểm) | FR-12 | NFR-01, NFR-03 | TC-17 (xóa thành công), TC-21 (xóa thiếu CSRF) |

### Truy vết NFR ↔ Test Case

| NFR | Test Case |
|---|---|
| NFR-01 Phân quyền | TC-19, TC-20, TC-25 |
| NFR-02 Bảo vệ mật khẩu | TC-05, TC-22 |
| NFR-03 Chống tấn công web (CSRF/XSS/SQLi/Upload/Open Redirect/Overposting) | TC-12, TC-15, TC-21, TC-23, TC-24, TC-26, TC-27 |
| NFR-04 Kiểm tra dữ liệu đầu vào | TC-04, TC-05, TC-14, TC-18, TC-28 |
| NFR-05 Responsive | TC-06, TC-07 |
| NFR-06 Unicode tiếng Việt | TC-10, TC-13 |
| NFR-07 Hiệu năng cơ bản | TC-07 (phân trang) |
| NFR-08 Bảo trì & cài đặt | Clean-install dry run Tuần 8 |
| NFR-09 Chống brute-force & ghi log | TC-26 |