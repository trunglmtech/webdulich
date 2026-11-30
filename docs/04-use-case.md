# 04. Sơ Đồ & Đặc Tả Chi Tiết Use Case

Tài liệu mô tả toàn bộ **18 Use Case (`UC-01` đến `UC-18`)** của hệ thống Website giới thiệu du lịch Nha Trang — gồm 12 Use Case cốt lõi (`UC-01`..`UC-12`), 4 Use Case cho bài viết cộng đồng & donate (`UC-13`..`UC-16`) và 2 Use Case cho đánh giá địa điểm (`UC-17`..`UC-18`) — bằng sơ đồ Mermaid và bảng đặc tả đầy đủ.

---

## 1. Sơ đồ Use Case tổng quát (Mermaid)

```mermaid
flowchart LR
    Guest(["Khách (vãng lai)"])
    User(["Người dùng (đã đăng nhập)"])
    Admin(["Admin"])

    subgraph Public["Phân hệ Công khai & Bài viết cộng đồng"]
        UC01(("UC-01 Xem trang chủ"))
        UC02(("UC-02 Xem danh sách và lọc"))
        UC03(("UC-03 Xem chi tiết địa điểm"))
        UC04(("UC-04 Tìm kiếm"))
        UC13(("UC-13 Đăng bài viết khu vực"))
        UC15(("UC-15 Ủng hộ bài viết"))
    end

    subgraph ReviewArea["Phân hệ Đánh giá địa điểm"]
        UC17(("UC-17 Gửi đánh giá địa điểm"))
        UC18(("UC-18 Sửa hoặc xóa đánh giá của mình"))
    end

    subgraph Auth["Phân hệ Tài khoản"]
        UC05(("UC-05 Đăng ký"))
        UC06(("UC-06 Đăng nhập"))
        UC07(("UC-07 Đăng xuất"))
    end

    subgraph AdminArea["Phân hệ Quản trị /Admin"]
        UC08(("UC-08 Xem Dashboard"))
        UC09(("UC-09 Quản lý danh mục"))
        UC10(("UC-10 Thêm địa điểm"))
        UC11(("UC-11 Sửa địa điểm"))
        UC12(("UC-12 Xóa địa điểm"))
        UC14(("UC-14 Duyệt hoặc từ chối bài viết"))
        UC16(("UC-16 Xác nhận ủng hộ đẩy bài viết"))
        INC1(("Kiểm tra quyền Admin"))
        INC2(("Upload và kiểm tra ảnh"))
    end

    %% Association
    Guest --- UC01
    Guest --- UC02
    Guest --- UC03
    Guest --- UC04
    Guest --- UC05
    Guest --- UC06
    Guest --- UC13
    Guest --- UC15
    User --- UC07
    User --- UC17
    User --- UC18
    Admin --- UC08
    Admin --- UC09
    Admin --- UC10
    Admin --- UC11
    Admin --- UC12
    Admin --- UC14
    Admin --- UC16

    %% Generalization giữa actor
    User ==>|"generalization"| Guest
    Admin ==>|"generalization"| User

    %% Include / Extend
    UC08 -.->|"«include»"| INC1
    UC09 -.->|"«include»"| INC1
    UC10 -.->|"«include»"| INC1
    UC11 -.->|"«include»"| INC1
    UC12 -.->|"«include»"| INC1
    UC14 -.->|"«include»"| INC1
    UC16 -.->|"«include»"| INC1
    UC10 -.->|"«include»"| INC2
    INC2 -.->|"«extend» khi đổi ảnh"| UC11
    INC2 -.->|"«extend» khi đính kèm ảnh"| UC13
    UC04 -.->|"«extend» khi nhập từ khóa"| UC02
    UC17 -.->|"«extend» từ trang chi tiết"| UC03
    UC18 -.->|"«extend» khi đã có đánh giá"| UC17
```

---

## 2. Đặc tả chi tiết từng Use Case

### UC-01: Xem trang chủ

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-01` |
| **Tác nhân** | Khách, Người dùng, Admin |
| **Mô tả** | Xem giới thiệu chung về du lịch Nha Trang, bài viết đang boost (**HOT**), danh mục và địa điểm nổi bật. |
| **Tiền điều kiện** | Website đang chạy và kết nối được SQL Server. |
| **Luồng chính** | 1. Truy cập `/`.<br>2. Hệ thống lấy các bài viết đang boost (`Articles.Status = 'approved'`, `BoostUntil > now`), các địa điểm nổi bật (`Places.IsPublished = 1`, `IsFeatured = 1`), nội dung mới nhất và danh sách `Categories`.<br>3. Hiển thị trang chủ responsive theo thứ tự ưu tiên: bài viết đang boost (**HOT**) → địa điểm `IsFeatured` → mới nhất. |
| **Luồng thay thế** | - **A1 (Chưa có bài boost/nổi bật)**: Hiển thị các địa điểm/bài viết công khai mới nhất hoặc thông báo đang cập nhật. |
| **Hậu điều kiện** | Trang chủ hiển thị đúng trên desktop và mobile, không lỗi HTTP. |

---

### UC-02: Xem danh sách địa điểm, lọc theo loại & 4 khu vực

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-02` |
| **Tác nhân** | Khách, Người dùng, Admin |
| **Mô tả** | Duyệt danh sách địa điểm du lịch công khai (`Places.IsPublished = 1`), lọc theo loại địa điểm và 4 khu vực, có phân trang. |
| **Tiền điều kiện** | CSDL có bảng `Categories` và `Places`. |
| **Luồng chính** | 1. Mở `/Places`, chọn danh mục và/hoặc khu vực (`nha-trang`, `bac-nha-trang`, `nam-nha-trang`, `tay-nha-trang`).<br>2. Hệ thống lọc `Places.IsPublished = 1` theo điều kiện và phân trang.<br>3. Hiển thị lưới thẻ địa điểm và thanh phân trang. |
| **Luồng thay thế** | - **A1 (Không có kết quả)**: Hiển thị thông báo trạng thái rỗng kèm nút đặt lại bộ lọc.<br>- **A2 (Tham số `region` không hợp lệ)**: Fallback về tất cả khu vực, không báo lỗi. |
| **Hậu điều kiện** | Hiển thị đúng danh sách địa điểm theo bộ lọc và số trang. |

---

### UC-03: Xem chi tiết địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-03` |
| **Tác nhân** | Khách, Người dùng, Admin |
| **Mô tả** | Xem đầy đủ thông tin địa điểm, điểm đánh giá trung bình và danh sách đánh giá công khai. |
| **Tiền điều kiện** | Địa điểm tồn tại trong `Places` và có `IsPublished = 1`. |
| **Luồng chính** | 1. Mở `/Places/Details/{id}`.<br>2. Hệ thống truy vấn địa điểm, tăng `ViewCount` lên 1, lấy điểm trung bình `AVG(Rating)` và danh sách `Reviews` (mới nhất trước) cùng tối đa 3 địa điểm cùng danh mục.<br>3. Hiển thị chi tiết địa điểm, khu vực đánh giá (kèm form gửi/sửa đánh giá nếu đã đăng nhập) và gợi ý liên quan. |
| **Luồng thay thế** | - **A1 (ID không tồn tại hoặc `IsPublished = 0`)**: Trả về HTTP `404 Not Found`. |
| **Hậu điều kiện** | Hiển thị đầy đủ thông tin địa điểm và đánh giá; `ViewCount` tăng thêm 1. |

---

### UC-04: Tìm kiếm địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-04` |
| **Tác nhân** | Khách, Người dùng, Admin |
| **Mô tả** | Tìm địa điểm theo từ khóa tiếng Việt kết hợp lọc danh mục và khu vực. |
| **Tiền điều kiện** | Website hoạt động bình thường. |
| **Luồng chính** | 1. Nhập từ khóa và gửi GET `/Places?keyword=...`.<br>2. Hệ thống `Trim()` từ khóa, truy vấn EF Core LINQ trên `Name`, `Summary`, `Address` với `IsPublished = 1`.<br>3. Hiển thị kết quả, giữ nguyên từ khóa và phân trang. |
| **Luồng thay thế** | - **A1 (Không có kết quả)**: Hiển thị thông báo không tìm thấy.<br>- **A2 (Từ khóa chứa XSS/SQLi)**: Tham số hóa SQL và HTML-encode an toàn. |
| **Hậu điều kiện** | Trả về kết quả tìm kiếm chính xác và an toàn. |

---

### UC-05: Đăng ký tài khoản người dùng

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-05` |
| **Tác nhân** | Khách |
| **Mô tả** | Tạo tài khoản mới với vai trò mặc định `User`. |
| **Tiền điều kiện** | Chưa đăng nhập. |
| **Luồng chính** | 1. Mở `/Account/Register`, nhập `FullName`, `Username`, `Email`, `Password`, `ConfirmPassword`.<br>2. Kiểm tra CSRF, validation, trùng `Username`/`Email`.<br>3. Hash mật khẩu bằng BCrypt (work factor 12), gán cứng `Role = 'User'`, lưu `Users` và chuyển tới `/Account/Login`. |
| **Luồng thay thế** | - **A1 (Dữ liệu sai / trùng lặp)**: Hiển thị lỗi validation trên form. |
| **Hậu điều kiện** | Bản ghi `Users` mới được tạo an toàn. |

---

### UC-06: Đăng nhập hệ thống

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-06` |
| **Tác nhân** | Khách |
| **Mô tả** | Xác thực tài khoản để sử dụng quyền `User` hoặc `Admin`. |
| **Tiền điều kiện** | Tài khoản tồn tại và `IsActive = 1`. |
| **Luồng chính** | 1. Mở `/Account/Login`, nhập `Username`/`Email` và `Password`.<br>2. Xác minh mật khẩu bằng `BCrypt.Verify`, cấp Cookie `NhaTrangTravel.Auth`.<br>3. Chuyển hướng tới `returnUrl` cục bộ hợp lệ hoặc `/Admin/Dashboard` (`Admin`) / `/` (`User`). |
| **Luồng thay thế** | - **A1 (Sai thông tin)**: Báo lỗi chung, tăng bộ đếm sai (5 lần khóa 15 phút).<br>- **A2 (`IsActive = 0`)**: Từ chối đăng nhập. |
| **Hậu điều kiện** | Thiết lập phiên đăng nhập hợp lệ qua Cookie. |

---

### UC-07: Đăng xuất hệ thống

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-07` |
| **Tác nhân** | Người dùng, Admin |
| **Mô tả** | Kết thúc phiên đăng nhập hiện tại. |
| **Tiền điều kiện** | Đang đăng nhập. |
| **Luồng chính** | 1. Gửi POST `/Account/Logout` kèm CSRF token.<br>2. Xóa Cookie xác thực và chuyển về `/`. |
| **Luồng thay thế** | - **A1 (Gửi GET)**: Không chấp nhận. |
| **Hậu điều kiện** | Cookie bị hủy. |

---

### UC-08: Xem bảng điều khiển quản trị (Admin Dashboard)

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-08` |
| **Tác nhân** | Admin |
| **Mô tả** | Xem thống kê tổng quan (địa điểm, danh mục, bài viết chờ duyệt, donate chờ xác nhận). |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`. |
| **Luồng chính** | 1. Truy cập `/Admin` hoặc `/Admin/Dashboard`.<br>2. Hệ thống tổng hợp số liệu từ CSDL và `IMemoryCache`, hiển thị Dashboard. |
| **Luồng thay thế** | - **A1 (Chưa đăng nhập / `User`)**: Trả 302 Login / 403 AccessDenied. |
| **Hậu điều kiện** | Số liệu khớp thực tế. |

---

### UC-09: Quản lý danh mục loại địa điểm (CRUD Categories)

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-09` |
| **Tác nhân** | Admin |
| **Mô tả** | Xem, thêm, sửa, xóa danh mục trong bảng `Categories`. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`. |
| **Luồng chính** | 1. Mở `/Admin/Categories`, thực hiện thêm/sửa/xóa kèm CSRF token.<br>2. Chặn trùng tên/slug và chặn xóa danh mục đang có địa điểm liên kết. |
| **Luồng thay thế** | - **A1 (Trùng tên hoặc còn địa điểm)**: Báo lỗi rõ ràng, không văng ngoại lệ SQL. |
| **Hậu điều kiện** | Bảng `Categories` được cập nhật nhất quán. |

---

### UC-10: Thêm mới địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-10` |
| **Tác nhân** | Admin |
| **Mô tả** | Tạo địa điểm chính thức trong `Places` kèm chọn khu vực và upload ảnh. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; có ít nhất 1 danh mục. |
| **Luồng chính** | 1. Mở `/Admin/Places/Create`, nhập thông tin, chọn danh mục, khu vực và ảnh.<br>2. Validate dữ liệu & ảnh (extension, MIME, magic bytes, ≤ 5MB), lưu bản ghi với `CreatedByUserId = admin.Id`. |
| **Luồng thay thế** | - **A1 (Dữ liệu/ảnh sai)**: Giữ nguyên form và báo lỗi tiếng Việt. |
| **Hậu điều kiện** | Địa điểm mới được lưu vào `Places`. |

---

### UC-11: Chỉnh sửa địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-11` |
| **Tác nhân** | Admin |
| **Mô tả** | Cập nhật thông tin, khu vực, trạng thái `IsFeatured`/`IsPublished` hoặc đổi ảnh địa điểm. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; địa điểm tồn tại. |
| **Luồng chính** | 1. Mở `/Admin/Places/Edit/{id}`, chỉnh sửa và nhấn Cập nhật.<br>2. Validate dữ liệu; nếu có ảnh mới thì lưu ảnh mới và xóa ảnh cũ; cập nhật `UpdatedAt`. |
| **Luồng thay thế** | - **A1 (ID không tồn tại)**: Trả 404.<br>- **A2 (Dữ liệu sai)**: Không ghi đè CSDL. |
| **Hậu điều kiện** | Bản ghi `Places` được cập nhật chính xác. |

---

### UC-12: Xóa địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-12` |
| **Tác nhân** | Admin |
| **Mô tả** | Xóa địa điểm khỏi `Places` (tự động xóa các `Reviews` liên quan qua `ON DELETE CASCADE`) và xóa tệp ảnh upload. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; địa điểm tồn tại. |
| **Luồng chính** | 1. Mở trang xác nhận `/Admin/Places/Delete/{id}`.<br>2. Gửi POST xác nhận kèm CSRF token → xóa bản ghi và tệp ảnh cục bộ. |
| **Luồng thay thế** | - **A1 (Thiếu CSRF / không phải Admin)**: Bị chặn (400 / 403 / 302). |
| **Hậu điều kiện** | Địa điểm và các đánh giá phụ thuộc không còn tồn tại. |

---

### UC-13: Khách đăng bài viết giới thiệu khu vực *(chờ duyệt)*

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-13` |
| **Tác nhân** | Khách, Người dùng, Admin *(không bắt buộc đăng nhập)* |
| **Mô tả** | Khách gửi bài viết chia sẻ trải nghiệm, giới thiệu một khu vực của Nha Trang vào bảng `Articles` ở trạng thái chờ duyệt. |
| **Tiền điều kiện** | Website hoạt động bình thường. |
| **Luồng chính** | 1. Khách mở `/Articles/Create`.<br>2. Nhập `Title`, `Summary` (tùy chọn), `Content`, chọn 1 trong 4 khu vực (`Region`), chọn `CategoryId` (tùy chọn), tải ảnh minh họa (tùy chọn), nhập `AuthorName` và `AuthorEmail` (tùy chọn).<br>3. Gửi POST kèm Anti-Forgery Token.<br>4. Hệ thống kiểm tra rate limit (`3 bài / 10 phút / IP`), CSRF, validation và ảnh (nếu có).<br>5. `ArticleService.SubmitAsync` sinh `Slug` duy nhất, gán `AuthorUserId` (nếu đã đăng nhập, ngược lại `NULL`) và luôn đặt `Status = 'pending'` (`ART-INV-1`).<br>6. Hiển thị thông báo bài viết đã được tiếp nhận và đang chờ Admin duyệt. |
| **Luồng thay thế** | - **A1 (Thiếu trường bắt buộc / `Region` hoặc email không hợp lệ)**: Báo lỗi validation, không lưu.<br>- **A2 (Ảnh sai định dạng / > 5MB)**: Từ chối upload.<br>- **A3 (Vượt rate limit 3 bài/10 phút/IP)**: Trả HTTP `429 Too Many Requests` và ghi log `Warning`. |
| **Hậu điều kiện** | Bản ghi `Articles` mới có `Status = 'pending'` và **chưa hiển thị** trên trang công khai. |

---

### UC-14: Admin duyệt / từ chối bài viết

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-14` |
| **Tác nhân** | Admin |
| **Mô tả** | Quản trị viên kiểm tra bài viết chờ duyệt trong `Articles` và quyết định duyệt công khai hoặc từ chối. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; có bài viết `Status = 'pending'`. |
| **Luồng chính** | 1. Admin mở `/Admin/Articles` xem danh sách bài viết chờ duyệt.<br>2. **Duyệt**: Gửi POST `/Admin/Articles/Approve/{id}` (CSRF) → `ArticleService.ApproveAsync` đặt `Status = 'approved'`, cập nhật `UpdatedAt` và ghi log.<br>3. **Từ chối**: Gửi POST `/Admin/Articles/Reject/{id}` (CSRF) → `ArticleService.RejectAsync` đặt `Status = 'rejected'`, cập nhật `UpdatedAt` và ghi log. |
| **Luồng thay thế** | - **A1 (Chưa đăng nhập / `User`)**: 302 Login / 403 AccessDenied.<br>- **A2 (Bài viết không tồn tại)**: 404 Not Found. |
| **Hậu điều kiện** | Bài viết `approved` hiển thị công khai ngay (`ART-INV-2`); bài viết `rejected` tiếp tục ẩn (truy cập trực tiếp trả 404). |

---

### UC-15: Khách ủng hộ (donate) bài viết

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-15` |
| **Tác nhân** | Khách, Người dùng, Admin |
| **Mô tả** | Khách chọn mức tiền ủng hộ mô phỏng cho một bài viết đang công khai để đẩy bài viết lên trang đầu (**HOT**). |
| **Tiền điều kiện** | Bài viết tồn tại trong `Articles` và có `Status = 'approved'`. |
| **Luồng chính** | 1. Từ trang chi tiết bài viết (`/Articles/{slug}`), khách nhấn **Ủng hộ bài viết**.<br>2. Chọn 1 trong 4 mức (`30.000đ`/7 ngày, `50.000đ`/15 ngày, `100.000đ`/30 ngày, `200.000đ`/60 ngày) và gửi POST `/Donations/Create/{articleId}` kèm CSRF.<br>3. `DonationService.CreatePendingRequest` kiểm tra bài viết `approved`, sinh mã tham chiếu và lưu vào `IMemoryCache` (TTL 24h).<br>4. Hiển thị hướng dẫn chuyển khoản mô phỏng. |
| **Luồng thay thế** | - **A1 (Bài viết không tồn tại hoặc chưa `approved`)**: Trả 404.<br>- **A2 (Mức tiền không hợp lệ)**: Báo lỗi validation.<br>- **A3 (Vượt rate limit)**: Trả HTTP `429`. |
| **Hậu điều kiện** | Yêu cầu chờ nằm trong `IMemoryCache`; `Articles.DonationTotal` và `BoostUntil` chưa thay đổi. |

---

### UC-16: Admin xác nhận ủng hộ và đẩy bài viết HOT

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-16` |
| **Tác nhân** | Admin |
| **Mô tả** | Admin xác nhận đã nhận tiền cho yêu cầu ủng hộ đang chờ để cộng `Articles.DonationTotal` và kéo dài `Articles.BoostUntil`. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; tồn tại yêu cầu hợp lệ trong `IMemoryCache`. |
| **Luồng chính** | 1. Admin mở `/Admin/Donations`.<br>2. Nhấn **Xác nhận** (POST `/Admin/Donations/Confirm/{requestId}` kèm CSRF).<br>3. `DonationService.ConfirmAsync` xóa yêu cầu khỏi cache nguyên tử, cộng `Articles.DonationTotal += Amount` và đặt `Articles.BoostUntil = max(now, BoostUntil) + N ngày`, ghi log `Information`. |
| **Luồng thay thế** | - **A1 (Yêu cầu hết hạn / đã xử lý)**: Báo không còn tồn tại, không cộng tiền.<br>- **A2 (Admin bấm Hủy / Dismiss)**: Xóa khỏi cache, không chạm CSDL. |
| **Hậu điều kiện** | Bài viết được gắn nhãn **HOT** và ưu tiên hiển thị ở đầu trang chủ cho tới khi hết hạn `BoostUntil`. |

---

### UC-17: Người dùng gửi đánh giá địa điểm

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-17` |
| **Tác nhân** | Người dùng, Admin *(bắt buộc đã đăng nhập)* |
| **Mô tả** | Người dùng đã đăng nhập chấm điểm (`1–5` sao) và viết nhận xét (tùy chọn) cho một địa điểm công khai; đánh giá hiển thị ngay không qua duyệt. |
| **Tiền điều kiện** | Đã đăng nhập (`User` hoặc `Admin`); địa điểm tồn tại và có `Places.IsPublished = 1`. |
| **Luồng chính** | 1. Trên trang chi tiết địa điểm (`/Places/Details/{id}`), người dùng chọn số sao `Rating` (`1–5`), nhập `Comment` (tùy chọn, ≤ 1000 ký tự) và nhấn **Gửi đánh giá** (POST `/Reviews/Submit` kèm CSRF).<br>2. Hệ thống kiểm tra `[Authorize]`, rate limit (`10 lần / 10 phút / user + IP`), CSRF và `ModelState.IsValid`.<br>3. `ReviewService.CreateOrUpdateAsync` lấy `UserId` từ Claims: nếu chưa có đánh giá cho `(PlaceId, UserId)` thì `INSERT` bản ghi mới vào `Reviews`; nếu đã có thì cập nhật bản ghi cũ (`REV-INV-3`).<br>4. Chuyển hướng lại `/Places/Details/{id}`: đánh giá mới **hiển thị ngay** (`REV-INV-2`) và điểm trung bình `AVG(Rating)` được tính lại tức thì. |
| **Luồng thay thế** | - **A1 (Khách chưa đăng nhập gửi request)**: Bị chặn với HTTP `302` chuyển hướng sang `/Account/Login`.<br>- **A2 (`Rating` ngoài khoảng `1–5` hoặc `Comment` > 1000 ký tự)**: Trả lỗi validation tiếng Việt, không lưu CSDL.<br>- **A3 (Nội dung `Comment` chứa `<script>`)**: Lưu an toàn và HTML-encode khi hiển thị, không thực thi JS.<br>- **A4 (Spam vượt rate limit `10 lần / 10 phút / user + IP`)**: Trả HTTP `429 Too Many Requests` và ghi log `Warning`. |
| **Hậu điều kiện** | Đánh giá được lưu trong `Reviews`, hiển thị ngay trên trang chi tiết địa điểm và cập nhật điểm trung bình. |

---

### UC-18: Người dùng sửa / xóa đánh giá của mình

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-18` |
| **Tác nhân** | Người dùng, Admin *(bắt buộc đã đăng nhập)* |
| **Mô tả** | Người dùng chỉnh sửa `Rating`/`Comment` hoặc xóa đánh giá mà chính mình đã gửi trước đó trên một địa điểm. |
| **Tiền điều kiện** | Đã đăng nhập và đã có bản ghi đánh giá của chính mình trong `Reviews`. |
| **Luồng chính** | 1. **Sửa đánh giá**: Trên trang chi tiết địa điểm, người dùng thay đổi `Rating` và/hoặc `Comment` trên biểu mẫu đánh giá của mình rồi nhấn **Cập nhật** (POST `/Reviews/Submit` kèm CSRF). Hệ thống xác minh `UserId` từ Claims, cập nhật `Rating`, `Comment`, `UpdatedAt` trên bản ghi cũ (không tạo bản ghi mới do `UQ_Reviews_Place_User`).<br>2. **Xóa đánh giá**: Người dùng nhấn **Xóa đánh giá** (POST `/Reviews/Delete/{id}` kèm CSRF). `ReviewService.DeleteOwnAsync(id, currentUserId)` kiểm tra đúng chủ sở hữu rồi xóa bản ghi.<br>3. Hệ thống chuyển hướng về `/Places/Details/{placeId}` và tính lại điểm trung bình `AVG(Rating)`. |
| **Luồng thay thế** | - **A1 (Cố sửa hoặc xóa đánh giá của người dùng khác)**: Hệ thống kiểm tra `review.UserId != currentUserId` và từ chối với HTTP `403 Forbidden` hoặc `404 Not Found`; dữ liệu không bị thay đổi.<br>- **A2 (Thiếu CSRF token hoặc chưa đăng nhập)**: Bị chặn với HTTP `400` / `302`. |
| **Hậu điều kiện** | Đánh giá của chính người dùng được cập nhật hoặc xóa thành công; điểm trung bình của địa điểm phản ánh đúng dữ liệu mới. |
