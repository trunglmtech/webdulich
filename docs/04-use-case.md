# 04. Sơ Đồ & Đặc Tả Chi Tiết Use Case

Tài liệu mô tả toàn bộ **16 Use Case (`UC-01` đến `UC-16`)** của hệ thống Website giới thiệu du lịch Nha Trang — gồm 12 Use Case cốt lõi (`UC-01`..`UC-12`) và 4 Use Case mở rộng cho review khách, duyệt bài và donate đẩy bài (`UC-13`..`UC-16`) — bằng sơ đồ Mermaid và bảng đặc tả đầy đủ (Tác nhân, Tiền điều kiện, Luồng chính, Luồng thay thế / Ngoại lệ, Hậu điều kiện).

---

## 1. Sơ đồ Use Case tổng quát (Mermaid)

```mermaid
flowchart LR
    Guest(["Khách truy cập (Guest)"])
    User(["Người dùng thường (User)"])
    Admin(["Quản trị viên (Admin)"])

    subgraph Public["Phân hệ Công khai & Cộng đồng"]
        UC01(("UC-01 Xem trang chủ"))
        UC02(("UC-02 Xem danh sách và lọc"))
        UC03(("UC-03 Xem chi tiết"))
        UC04(("UC-04 Tìm kiếm"))
        UC13(("UC-13 Gửi bài review"))
        UC15(("UC-15 Ủng hộ (donate) bài"))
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
        UC14(("UC-14 Duyệt hoặc từ chối bài review"))
        UC16(("UC-16 Xác nhận ủng hộ đẩy bài"))
        INC1(("Kiểm tra quyền Admin"))
        INC2(("Upload và kiểm tra ảnh"))
    end

    %% Association: đường liền, không mũi tên
    Guest --- UC01
    Guest --- UC02
    Guest --- UC03
    Guest --- UC04
    Guest --- UC05
    Guest --- UC06
    Guest --- UC13
    Guest --- UC15
    User --- UC07
    Admin --- UC08
    Admin --- UC09
    Admin --- UC10
    Admin --- UC11
    Admin --- UC12
    Admin --- UC14
    Admin --- UC16

    %% Generalization giữa actor: con trỏ về cha (tam giác rỗng trong UML)
    User ==>|"generalization"| Guest
    Admin ==>|"generalization"| User

    %% Include / Extend: nét đứt, có stereotype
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
    UC15 -.->|"«extend» từ trang chi tiết"| UC03
```

> **Quy ước UML áp dụng (review N4)**: Association giữa actor và use case là **đường liền không mũi tên** (`---`). Generalization giữa actor vẽ bằng **mũi tên đậm từ actor con về actor cha** (thay thế tam giác rỗng do Mermaid không hỗ trợ). `«include»` có mũi tên nét đứt từ use case gốc **tới** use case được bao hàm (luôn xảy ra). `«extend»` có mũi tên nét đứt từ use case mở rộng **về** use case gốc (chỉ xảy ra khi có điều kiện).

---

## 2. Đặc tả chi tiết từng Use Case

### UC-01: Xem trang chủ & địa điểm nổi bật

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-01` |
| **Tác nhân** | Guest, User, Admin |
| **Mô tả** | Người dùng truy cập trang chủ để xem giới thiệu chung về du lịch Nha Trang, các danh mục và danh sách địa điểm nổi bật. |
| **Tiền điều kiện** | Website đang chạy và kết nối được CSDL SQL Server. |
| **Luồng chính** | 1. Người dùng truy cập đường dẫn `/`.<br>2. `HomeController.Index` gọi `PlaceService` lấy danh sách địa điểm có `IsPublished = true`, sắp xếp ưu tiên bài đang được đẩy (**HOT**, `BoostUntil > now` giảm dần) → `IsFeatured = true` → `CreatedAt` giảm dần (tối đa 6 địa điểm) cùng danh sách `Categories` theo `DisplayOrder`.<br>3. Hệ thống hiển thị trang chủ gồm banner, thanh tìm kiếm nhanh, danh mục, bộ lọc 4 khu vực và thẻ địa điểm nổi bật (kèm badge **HOT** cho bài đang boost) theo bố cục responsive. |
| **Luồng thay thế** | - **A1 (Chưa có địa điểm nổi bật)**: Hệ thống lấy 6 địa điểm mới nhất có `IsPublished = true`, hoặc hiển thị thông báo đang cập nhật nội dung. |
| **Hậu điều kiện** | Trang chủ hiển thị đúng trên cả máy tính và điện thoại, không lỗi HTTP. |

---

### UC-02: Xem danh sách địa điểm, lọc theo loại & 4 khu vực

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-02` |
| **Tác nhân** | Guest, User, Admin |
| **Mô tả** | Người dùng duyệt danh sách tất cả địa điểm du lịch công khai, có thể lọc theo loại địa điểm, lọc theo 4 khu vực (`Nha Trang`, `Bắc Nha Trang`, `Nam Nha Trang`, `Tây Nha Trang`) và chuyển trang. |
| **Tiền điều kiện** | CSDL có bảng `Categories` và `Places`. |
| **Luồng chính** | 1. Người dùng vào mục **Địa điểm** (`/Places`), chọn danh mục (`/Places?categoryId=1`) và/hoặc chọn khu vực (`/Places?region=bac-nha-trang`).<br>2. Hệ thống truy vấn các địa điểm có `IsPublished = true`, lọc theo `CategoryId` và `Region` (nếu hợp lệ), sắp xếp ưu tiên bài đang boost (`BoostUntil > now`) → `IsFeatured` → `CreatedAt` giảm dần, sau đó phân trang (mặc định 6–9 mục/trang).<br>3. Hệ thống hiển thị lưới thẻ địa điểm (ảnh, nhãn **HOT** nếu đang boost, tên, loại, khu vực, điểm đánh giá nếu là bài review, mô tả ngắn, địa chỉ) và thanh phân trang. |
| **Luồng thay thế** | - **A1 (Danh mục/khu vực chưa có địa điểm)**: Hiển thị thông báo *"Hiện chưa có địa điểm nào phù hợp bộ lọc"* kèm nút quay lại tất cả địa điểm.<br>- **A2 (Số trang không hợp lệ `page <= 0` hoặc vượt tổng trang)**: Hệ thống tự chuẩn hóa về trang 1 hoặc trang cuối.<br>- **A3 (Tham số `region` không thuộc 4 khóa hợp lệ)**: Hệ thống tự fallback hiển thị tất cả khu vực, không phát sinh lỗi. |
| **Hậu điều kiện** | Hiển thị đúng tập địa điểm theo bộ lọc, thứ tự ưu tiên HOT và số trang hiện tại. |

---

### UC-03: Xem chi tiết địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-03` |
| **Tác nhân** | Guest, User, Admin |
| **Mô tả** | Người dùng nhấn vào một địa điểm để xem đầy đủ thông tin và hình ảnh. |
| **Tiền điều kiện** | Địa điểm tồn tại trong bảng `Places` và có `IsPublished = true`. |
| **Luồng chính** | 1. Người dùng nhấn nút **Xem chi tiết** trên thẻ địa điểm (`/Places/Details/{id}`).<br>2. Hệ thống truy vấn địa điểm kèm thông tin `Category` tương ứng.<br>3. Hệ thống tăng `ViewCount` lên 1 và lấy tối đa 3 địa điểm cùng danh mục (khác địa điểm hiện tại).<br>4. Hệ thống hiển thị trang chi tiết đầy đủ: ảnh lớn, tên, danh mục, địa chỉ, giờ mở cửa, giá vé, mô tả chi tiết và khu vực gợi ý liên quan. |
| **Luồng thay thế** | - **A1 (ID không tồn tại hoặc địa điểm có `IsPublished = false`)**: Hệ thống trả về HTTP `404 Not Found` với trang thông báo thân thiện và nút quay lại danh sách. |
| **Hậu điều kiện** | Thông tin địa điểm được hiển thị đầy đủ; `ViewCount` tăng thêm 1. |

---

### UC-04: Tìm kiếm địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-04` |
| **Tác nhân** | Guest, User, Admin |
| **Mô tả** | Người dùng nhập từ khóa tìm kiếm (và tùy chọn chọn loại địa điểm) để tìm nhanh địa điểm mong muốn. |
| **Tiền điều kiện** | Website hoạt động bình thường. |
| **Luồng chính** | 1. Người dùng nhập từ khóa vào ô tìm kiếm (trên trang chủ hoặc trang danh sách), chọn danh mục (tùy chọn) và nhấn **Tìm kiếm**.<br>2. Hệ thống gửi GET `/Places?keyword=...&categoryId=...`.<br>3. Hệ thống làm sạch khoảng trắng đầu/cuối (`Trim()`), truy vấn EF Core LINQ các địa điểm `IsPublished = true` có `Name`, `Summary` hoặc `Address` chứa từ khóa (kèm lọc `CategoryId` nếu có).<br>4. Hệ thống hiển thị số lượng kết quả tìm được, giữ lại từ khóa đã nhập trong ô tìm kiếm và phân trang kết quả. |
| **Luồng thay thế** | - **A1 (Không có kết quả phù hợp)**: Hiển thị thông báo *"Không tìm thấy địa điểm nào khớp với từ khóa '...'"* kèm nút đặt lại bộ lọc.<br>- **A2 (Từ khóa rỗng/chỉ có khoảng trắng)**: Hiển thị lại danh sách tất cả địa điểm công khai.<br>- **A3 (Từ khóa chứa ký tự đặc biệt / mã `<script>` hoặc SQL)**: EF Core tham số hóa truy vấn và Razor HTML-encode từ khóa khi hiển thị lại, đảm bảo không lỗi và không thực thi mã độc. |
| **Hậu điều kiện** | Người dùng nhận được đúng kết quả tìm kiếm hoặc thông báo không có kết quả an toàn. |

---

### UC-05: Đăng ký tài khoản người dùng

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-05` |
| **Tác nhân** | Guest |
| **Mô tả** | Khách truy cập tạo tài khoản mới với vai trò mặc định `User`. |
| **Tiền điều kiện** | Người dùng chưa đăng nhập. |
| **Luồng chính** | 1. Khách truy cập `/Account/Register`.<br>2. Khách nhập `FullName`, `Username`, `Email`, `Password`, `ConfirmPassword` và nhấn **Đăng ký**.<br>3. Hệ thống kiểm tra Anti-Forgery Token và `ModelState.IsValid`.<br>4. `AuthService` kiểm tra `Username` và `Email` chưa tồn tại trong bảng `Users`.<br>5. Hệ thống băm mật khẩu bằng BCrypt (work factor 12), gán cứng `Role = "User"`, `IsActive = true`, lưu vào CSDL.<br>6. Chuyển hướng sang `/Account/Login` kèm thông báo đăng ký thành công. |
| **Luồng thay thế** | - **A1 (Dữ liệu không hợp lệ / mật khẩu xác nhận không khớp)**: Trả lại form kèm thông báo lỗi theo từng trường.<br>- **A2 (Trùng `Username` hoặc `Email`)**: Trả lại form và báo lỗi trùng lặp cụ thể. |
| **Hậu điều kiện** | Bản ghi `Users` mới được lưu với `PasswordHash` dạng BCrypt và `Role = 'User'`. |

---

### UC-06: Đăng nhập hệ thống

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-06` |
| **Tác nhân** | Guest |
| **Mô tả** | Người dùng xác thực danh tính bằng tài khoản để sử dụng quyền tương ứng (`User` hoặc `Admin`). |
| **Tiền điều kiện** | Tài khoản đã tồn tại trong bảng `Users` và có `IsActive = true`. |
| **Luồng chính** | 1. Người dùng truy cập `/Account/Login` (hoặc bị chuyển hướng từ `/Admin/*` kèm `returnUrl`).<br>2. Người dùng nhập `Username` (hoặc `Email`) và `Password`, nhấn **Đăng nhập**.<br>3. Hệ thống kiểm tra Anti-Forgery Token và `ModelState.IsValid`.<br>4. `AuthService` tìm người dùng theo `Username`/`Email`, kiểm tra `IsActive == true` và xác minh mật khẩu bằng `BCrypt.Verify`.<br>5. Hệ thống cấp Cookie xác thực `HttpOnly` chứa Claims (`UserId`, `Username`, `FullName`, `Role`).<br>6. Nếu có `returnUrl` cục bộ hợp lệ (`Url.IsLocalUrl`), chuyển hướng tới `returnUrl`; nếu không, chuyển `Admin` tới `/Admin/Dashboard` và `User` tới `/`. |
| **Luồng thay thế** | - **A1 (Bỏ trống trường bắt buộc)**: Hiển thị lỗi validation ngay trên form.<br>- **A2 (Sai tên đăng nhập hoặc sai mật khẩu)**: Hiển thị thông báo chung *"Tên đăng nhập hoặc mật khẩu không đúng."* và không cấp cookie.<br>- **A3 (Tài khoản bị khóa `IsActive = false`)**: Từ chối đăng nhập và hiển thị thông báo tài khoản đang bị vô hiệu hóa. |
| **Hậu điều kiện** | Phiên đăng nhập hợp lệ được thiết lập qua Cookie mã hóa. |

---

### UC-07: Đăng xuất hệ thống

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-07` |
| **Tác nhân** | User, Admin |
| **Mô tả** | Người dùng kết thúc phiên làm việc hiện tại. |
| **Tiền điều kiện** | Người dùng đang đăng nhập. |
| **Luồng chính** | 1. Người dùng nhấn nút **Đăng xuất** (form POST có Anti-Forgery Token gửi tới `/Account/Logout`).<br>2. Hệ thống gọi `HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)` để xóa Cookie xác thực.<br>3. Hệ thống chuyển hướng về trang chủ `/` kèm thông báo đã đăng xuất. |
| **Luồng thay thế** | - **A1 (Gửi request GET trực tiếp tới `/Account/Logout`)**: Không thực hiện đăng xuất (chỉ chấp nhận HTTP POST có CSRF token). |
| **Hậu điều kiện** | Cookie xác thực bị hủy; truy cập lại `/Admin/*` sẽ bị chuyển hướng về `/Account/Login`. |

---

### UC-08: Xem bảng điều khiển quản trị (Admin Dashboard)

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-08` |
| **Tác nhân** | Admin |
| **Mô tả** | Quản trị viên xem tổng quan số liệu nội dung của website. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`. |
| **Luồng chính** | 1. Admin truy cập `/Admin` hoặc `/Admin/Dashboard`.<br>2. Hệ thống xác thực quyền `[Authorize(Roles = "Admin")]`.<br>3. Hệ thống tổng hợp tổng số địa điểm, số địa điểm đang hiển thị, số địa điểm nổi bật, số danh mục, tổng lượt xem và danh sách 5 địa điểm cập nhật gần nhất.<br>4. Hiển thị giao diện Dashboard cùng thanh điều hướng sang Quản lý địa điểm và Quản lý danh mục. |
| **Luồng thay thế** | - **A1 (Chưa đăng nhập)**: Chuyển hướng `/Account/Login?ReturnUrl=/Admin`.<br>- **A2 (Đăng nhập bằng `Role = 'User'`)**: Trả về HTTP `403` hiển thị trang `/Account/AccessDenied`. |
| **Hậu điều kiện** | Dashboard hiển thị số liệu khớp thực tế CSDL. |

---

### UC-09: Quản lý danh mục loại địa điểm (CRUD Categories)

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-09` |
| **Tác nhân** | Admin |
| **Mô tả** | Admin xem, thêm mới, chỉnh sửa và xóa các loại địa điểm trong bảng `Categories`. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`. |
| **Luồng chính** | 1. Admin mở `/Admin/Categories` để xem bảng danh mục kèm số lượng địa điểm thuộc từng danh mục.<br>2. **Thêm mới**: Nhấn *Thêm danh mục* → nhập `Name`, `Description`, `DisplayOrder` → hệ thống sinh `Slug`, kiểm tra trùng tên/slug và lưu.<br>3. **Chỉnh sửa**: Nhấn *Sửa* → cập nhật thông tin → lưu và cập nhật `UpdatedAt`.<br>4. **Xóa**: Nhấn *Xóa* → xác nhận trên trang xác nhận (POST + CSRF token) → xóa danh mục nếu không có địa điểm nào đang tham chiếu. |
| **Luồng thay thế** | - **A1 (Tên danh mục để trống hoặc đã tồn tại)**: Báo lỗi validation ngay trên form.<br>- **A2 (Xóa danh mục đang có địa điểm liên kết)**: Chặn thao tác xóa và hiển thị thông báo *"Không thể xóa danh mục vì vẫn còn X địa điểm đang sử dụng."* |
| **Hậu điều kiện** | Dữ liệu bảng `Categories` được cập nhật nhất quán, không vi phạm khóa ngoại. |

---

### UC-10: Thêm mới địa điểm du lịch (kèm upload ảnh)

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-10` |
| **Tác nhân** | Admin |
| **Mô tả** | Admin tạo mới một bài giới thiệu địa điểm du lịch Nha Trang và tải lên hình ảnh đại diện. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; tồn tại ít nhất 1 danh mục trong `Categories`. |
| **Luồng chính** | 1. Admin vào `/Admin/Places/Create`.<br>2. Admin nhập `Name`, chọn `CategoryId` và khu vực `Region` (1 trong 4 khu vực), nhập `Summary`, `Description`, `Address`, `OpeningHours`, `TicketPrice`, chọn tệp ảnh `ImageFile`, chọn trạng thái `IsFeatured` / `IsPublished`, sau đó nhấn **Lưu**.<br>3. Hệ thống kiểm tra quyền Admin, Anti-Forgery Token và `ModelState.IsValid`.<br>4. Nếu có ảnh tải lên, `LocalFileUploadService` kiểm tra định dạng (`.jpg`, `.jpeg`, `.png`, `.webp`), MIME, magic bytes và dung lượng `≤ 5MB`, rồi lưu với tên GUID vào `wwwroot/uploads/places/`.<br>5. Hệ thống sinh `Slug` duy nhất, gán `CreatedByUserId` từ Claims của Admin, `OwnerType = 'admin'`, `ApprovalStatus = 'approved'`, lưu bản ghi vào `Places`.<br>6. Chuyển hướng về `/Admin/Places` kèm thông báo thêm thành công. |
| **Luồng thay thế** | - **A1 (Thiếu trường bắt buộc / vượt độ dài / chưa chọn danh mục)**: Giữ nguyên dữ liệu đã nhập và hiển thị thông báo lỗi tiếng Việt.<br>- **A2 (Tệp ảnh sai định dạng, giả mạo phần mở rộng hoặc vượt quá 5MB)**: Từ chối lưu tệp và trả lỗi validation ở trường hình ảnh.<br>- **A3 (Không upload ảnh)**: Cho phép lưu với ảnh mặc định hoặc `ImageUrl = NULL` (hiển thị ảnh placeholder ở UI). |
| **Hậu điều kiện** | Địa điểm mới xuất hiện trong bảng `Places` và hiển thị trên trang công khai nếu `IsPublished = true`. |

---

### UC-11: Chỉnh sửa địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-11` |
| **Tác nhân** | Admin |
| **Mô tả** | Admin cập nhật thông tin, trạng thái hiển thị hoặc thay đổi hình ảnh của địa điểm đã có. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; địa điểm cần sửa tồn tại. |
| **Luồng chính** | 1. Admin nhấn **Sửa** tại `/Admin/Places/Edit/{id}`.<br>2. Hệ thống tải thông tin hiện tại và ảnh hiện tại lên form.<br>3. Admin chỉnh sửa dữ liệu, tùy chọn tải lên ảnh mới và nhấn **Cập nhật**.<br>4. Hệ thống kiểm tra hợp lệ dữ liệu (và validate ảnh mới nếu có).<br>5. Nếu có ảnh mới hợp lệ: lưu ảnh mới, cập nhật `ImageUrl`, và xóa tệp ảnh cũ trong `wwwroot/uploads/places/` (nếu không phải ảnh seed). Nếu không chọn ảnh mới: giữ nguyên `ImageUrl` cũ.<br>6. Cập nhật `UpdatedAt` và lưu vào SQL Server; chuyển hướng về `/Admin/Places` kèm thông báo thành công. |
| **Luồng thay thế** | - **A1 (ID không tồn tại)**: Trả về HTTP `404 Not Found`.<br>- **A2 (Dữ liệu nhập sai hoặc ảnh mới không hợp lệ)**: Không ghi đè CSDL, hiển thị lỗi chi tiết trên form.<br>- **A3 (Sửa bài review đang `pending`/`rejected`)**: Cho phép chỉnh sửa nội dung nhưng **không được tự động đặt `IsPublished = true`** (vi phạm bất biến `INV-3`); muốn xuất bản phải đi qua `UC-14` (Duyệt bài). |
| **Hậu điều kiện** | Bản ghi `Places` được cập nhật đúng thông tin mới; không để lại tệp ảnh rác khi thay ảnh. |

---

### UC-12: Xóa địa điểm du lịch

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-12` |
| **Tác nhân** | Admin |
| **Mô tả** | Admin xóa vĩnh viễn một địa điểm khỏi hệ thống sau khi xác nhận. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; địa điểm tồn tại. |
| **Luồng chính** | 1. Admin nhấn **Xóa** trên dòng địa điểm tại `/Admin/Places`.<br>2. Hệ thống hiển thị màn hình xác nhận `/Admin/Places/Delete/{id}` gồm tên, danh mục và ảnh của địa điểm sắp xóa.<br>3. Admin nhấn **Xác nhận xóa** (POST `/Admin/Places/Delete/{id}` kèm Anti-Forgery Token).<br>4. Hệ thống xóa bản ghi khỏi bảng `Places` và xóa tệp ảnh upload tương ứng trên ổ đĩa (nếu thuộc thư mục upload người dùng).<br>5. Chuyển hướng về `/Admin/Places` kèm thông báo xóa thành công. |
| **Luồng thay thế** | - **A1 (Admin nhấn Hủy)**: Quay về `/Admin/Places`, dữ liệu giữ nguyên.<br>- **A2 (ID không tồn tại)**: Trả về HTTP `404 Not Found`.<br>- **A3 (Request thiếu Anti-Forgery Token hoặc không có quyền Admin)**: Bị chặn bởi middleware (HTTP `400` / `403` / `302`). |
| **Hậu điều kiện** | Địa điểm không còn tồn tại trong CSDL và không còn hiển thị ở trang công khai. |

---

### UC-13: Khách gửi bài review địa điểm *(Mở rộng)*

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-13` |
| **Tác nhân** | Guest, User, Admin *(không yêu cầu đăng nhập)* |
| **Mô tả** | Khách du lịch gửi bài giới thiệu/review trải nghiệm về một địa điểm tại Nha Trang vào hàng đợi chờ quản trị viên xét duyệt. |
| **Tiền điều kiện** | Website hoạt động bình thường; tồn tại ít nhất 1 danh mục trong bảng `Categories`. |
| **Luồng chính** | 1. Khách mở trang gửi bài review (`/Reviews/Create`).<br>2. Khách nhập tiêu đề (`Name`), chọn danh mục (`CategoryId`), chọn 1 trong 4 khu vực (`Region`), nhập tóm tắt (`Summary`), nội dung chi tiết (`Description`), địa chỉ (`Address`), chọn điểm đánh giá `1–5` sao (`Rating`), nhập tên người gửi (`AuthorName`), email tùy chọn (`AuthorEmail`) và tùy chọn tải lên tệp ảnh (`ImageFile`).<br>3. Khách nhấn **Gửi bài review** (HTTP POST có Anti-Forgery Token).<br>4. Hệ thống kiểm tra rate limit policy `"tourist-post"`, giới hạn số bài gửi theo IP/ngày (`IMemoryCache`), Anti-Forgery Token và `ModelState.IsValid`.<br>5. Nếu có ảnh tải lên, `LocalFileUploadService` kiểm tra định dạng, MIME, magic bytes và dung lượng `≤ 5MB`.<br>6. `TouristPostService.SubmitAsync` tạo bản ghi mới trong `Places` với `OwnerType = 'tourist'`, `ApprovalStatus = 'pending'`, `IsPublished = false` và `DonationTotal = 0`.<br>7. Hệ thống hiển thị trang thông báo đã tiếp nhận bài viết và đang chờ quản trị viên duyệt. |
| **Luồng thay thế** | - **A1 (Thiếu trường bắt buộc, `Rating` ngoài khoảng `1–5`, `Region` hoặc email không hợp lệ)**: Giữ lại các trường đã nhập và hiển thị thông báo lỗi validation tiếng Việt; không lưu CSDL.<br>- **A2 (Tệp ảnh sai định dạng, giả đuôi hoặc > 5MB)**: Từ chối upload và báo lỗi tại trường ảnh.<br>- **A3 (Gửi spam vượt rate limit hoặc vượt giới hạn bài/IP/ngày)**: Chặn request với HTTP `429 Too Many Requests` hoặc thông báo vượt giới hạn, ghi log `Warning`.<br>- **A4 (Nội dung chứa mã `<script>`)**: Dữ liệu được lưu an toàn và HTML-encode khi hiển thị trên cả trang duyệt của Admin và trang công khai, không thực thi JS. |
| **Hậu điều kiện** | Bản ghi `Places` mới tồn tại ở trạng thái `pending` với `IsPublished = false` và **chưa hiển thị** trên các trang công khai. |

---

### UC-14: Admin duyệt / từ chối bài review *(Mở rộng)*

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-14` |
| **Tác nhân** | Admin |
| **Mô tả** | Quản trị viên kiểm tra nội dung các bài review do khách gửi và quyết định duyệt cho hiển thị công khai hoặc từ chối. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; tồn tại ít nhất một bài viết có `OwnerType = 'tourist'` và `ApprovalStatus = 'pending'`. |
| **Luồng chính** | 1. Admin truy cập `/Admin/TouristPosts` để xem danh sách bài review chờ duyệt (`ApprovalStatus = 'pending'`).<br>2. Admin xem tiêu đề, khu vực, điểm đánh giá, tên/email khách gửi, nội dung và ảnh đính kèm (tất cả đều được HTML-encode an toàn).<br>3. **Trường hợp Duyệt**: Admin nhấn **Duyệt bài** (POST `/Admin/TouristPosts/Approve/{id}` kèm Anti-Forgery Token) → `TouristPostService.ApproveAsync` đặt `IsPublished = true`, `ApprovalStatus = 'approved'`, cập nhật `UpdatedAt` và ghi log.<br>4. **Trường hợp Từ chối**: Admin nhấn **Từ chối** (POST `/Admin/TouristPosts/Reject/{id}` kèm Anti-Forgery Token) → `TouristPostService.RejectAsync` đặt `IsPublished = false`, `ApprovalStatus = 'rejected'`, cập nhật `UpdatedAt` và ghi log.<br>5. Hệ thống chuyển hướng về `/Admin/TouristPosts` kèm thông báo kết quả xử lý. |
| **Luồng thay thế** | - **A1 (Chưa đăng nhập hoặc vai trò `User`)**: Chuyển hướng `/Account/Login` (HTTP `302`) hoặc từ chối HTTP `403` (`/Account/AccessDenied`).<br>- **A2 (Bài viết không tồn tại hoặc không thuộc `OwnerType = 'tourist'`)**: Trả về HTTP `404 Not Found`.<br>- **A3 (Thiếu Anti-Forgery Token)**: Chặn request với HTTP `400 Bad Request`. |
| **Hậu điều kiện** | Bài được duyệt hiển thị công khai ngay trên trang chủ/danh sách/chi tiết; bài bị từ chối tiếp tục ẩn (truy cập trực tiếp trả `404`). |

---

### UC-15: Khách ủng hộ (donate) bài review *(Mở rộng)*

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-15` |
| **Tác nhân** | Guest, User, Admin |
| **Mô tả** | Khách đang xem một bài review/địa điểm công khai chọn mức tiền ủng hộ mô phỏng để đẩy bài lên đầu trang chủ và danh sách. |
| **Tiền điều kiện** | Bài review/địa điểm tồn tại và đang hiển thị công khai (`IsPublished = true`). |
| **Luồng chính** | 1. Trên trang chi tiết địa điểm/review (`/Places/Details/{id}`), khách nhấn nút **Ủng hộ bài viết**.<br>2. Hệ thống hiển thị form chọn 1 trong 4 mức tiền cố định: `30.000đ` (7 ngày), `50.000đ` (15 ngày), `100.000đ` (30 ngày), `200.000đ` (60 ngày) cùng ô tên người ủng hộ / lời nhắn (tùy chọn).<br>3. Khách chọn mức tiền và nhấn **Tạo yêu cầu ủng hộ** (POST `/Donations/Create/{placeId}` kèm Anti-Forgery Token).<br>4. Hệ thống kiểm tra rate limit policy `"donate"`, Anti-Forgery Token, `placeId` công khai và mức tiền thuộc 4 mức quy định.<br>5. `DonationService.CreatePendingRequest` sinh mã tham chiếu chuyển khoản duy nhất và lưu yêu cầu chờ xác nhận vào `IMemoryCache` (TTL 24 giờ).<br>6. Hệ thống hiển thị trang hướng dẫn chuyển khoản mô phỏng (số tiền, mã tham chiếu, số ngày đẩy bài tương ứng) kèm lưu ý chờ Admin xác nhận. |
| **Luồng thay thế** | - **A1 (Bài viết không tồn tại hoặc chưa được xuất bản `IsPublished = false`)**: Trả về HTTP `404 Not Found`.<br>- **A2 (Mức tiền không thuộc 4 mức cho phép)**: Trả lỗi validation trên form, không tạo yêu cầu.<br>- **A3 (Gửi quá nhiều request liên tiếp vượt rate limit `"donate"`)**: Trả về HTTP `429 Too Many Requests` và ghi log `Warning`. |
| **Hậu điều kiện** | Yêu cầu ủng hộ xuất hiện trong danh sách chờ xác nhận của Admin (lưu trong `IMemoryCache`, TTL 24 giờ); `DonationTotal` và `BoostUntil` trong CSDL **chưa thay đổi** cho tới khi Admin xác nhận. |

---

### UC-16: Admin xác nhận ủng hộ và đẩy bài lên đầu *(Mở rộng)*

| Thuộc tính | Nội dung |
|---|---|
| **Mã UC** | `UC-16` |
| **Tác nhân** | Admin |
| **Mô tả** | Quản trị viên xác nhận đã nhận tiền chuyển khoản cho một yêu cầu ủng hộ đang chờ, qua đó cộng tổng tiền ủng hộ và đẩy bài lên đầu trang chủ/danh sách trong số ngày tương ứng. |
| **Tiền điều kiện** | Đã đăng nhập với `Role = 'Admin'`; tồn tại yêu cầu ủng hộ hợp lệ trong `IMemoryCache`. |
| **Luồng chính** | 1. Admin truy cập `/Admin/Donations` để xem danh sách các yêu cầu ủng hộ đang chờ xác nhận từ `IMemoryCache` (mã tham chiếu, tên bài viết, mức tiền, số ngày đẩy, thời điểm tạo).<br>2. Admin đối chiếu giao dịch mô phỏng và nhấn **Xác nhận đã nhận tiền** (POST `/Admin/Donations/Confirm/{requestId}` kèm Anti-Forgery Token).<br>3. `DonationService.ConfirmAsync` kiểm tra yêu cầu tồn tại trong cache, truy vấn bản ghi `Places` tương ứng trong SQL Server.<br>4. Hệ thống cộng `DonationTotal += Amount` và đặt `BoostUntil = max(now, BoostUntil) + N ngày` (7 / 15 / 30 / 60 ngày theo mức tiền), cập nhật `UpdatedAt` và lưu SQL Server.<br>5. Hệ thống xóa yêu cầu đã xử lý khỏi danh sách chờ trong `IMemoryCache`, ghi log `Information` và chuyển hướng về `/Admin/Donations` kèm thông báo thành công. |
| **Luồng thay thế** | - **A1 (Chưa đăng nhập hoặc vai trò `User`)**: Chuyển hướng `/Account/Login` (HTTP `302`) hoặc từ chối HTTP `403` (`/Account/AccessDenied`).<br>- **A2 (Yêu cầu đã hết hạn TTL 24h, đã xác nhận trước đó hoặc mất do ứng dụng restart)**: Thao tác lấy/xóa cache nguyên tử thất bại → hiển thị thông báo yêu cầu không còn tồn tại trong hàng đợi, không cộng tiền.<br>- **A3 (Bài viết đã bị xóa trước khi xác nhận)**: Xóa yêu cầu khỏi cache và báo bài viết không còn tồn tại.<br>- **A4 (Admin chọn Hủy bỏ / Dismiss yêu cầu mồ côi)**: Admin nhấn **Hủy yêu cầu** (`POST /Admin/Donations/Dismiss/{requestId}` kèm CSRF) khi khách không chuyển khoản hoặc nhập sai → hệ thống **chỉ xóa yêu cầu khỏi `IMemoryCache`** và ghi log, tuyệt đối không thay đổi `DonationTotal` hay `BoostUntil`. |
| **Hậu điều kiện** | `Places.DonationTotal` tăng đúng số tiền, `Places.BoostUntil` được cộng dồn đúng số ngày; bài viết mang nhãn **HOT** và hiển thị ở đầu trang chủ/danh sách cho đến khi hết hạn `BoostUntil`. |
