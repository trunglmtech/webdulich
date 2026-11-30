# 01. Phân Tích Yêu Cầu Hệ Thống

Tài liệu đặc tả phạm vi bài toán, tác nhân sử dụng (Actors), yêu cầu chức năng (FR), yêu cầu phi chức năng (NFR), danh mục Use Case và ma trận truy vết giữa chuẩn đầu ra môn học (**CLO1 – CLO4**), Use Case và Test Case cho đồ án **Website giới thiệu du lịch Nha Trang bằng ASP.NET MVC**.

---

## 1. Bối cảnh & Phạm vi hệ thống

### 1.1. Mục tiêu
Xây dựng ứng dụng web giới thiệu các địa điểm du lịch nổi bật tại thành phố biển Nha Trang (Khánh Hòa), tách bạch rõ 3 loại nội dung:
- **Địa điểm du lịch chính thức (`Places`)**: do **Quản trị viên (`Admin`)** tạo, chỉnh sửa, xuất bản và xóa.
- **Bài viết giới thiệu khu vực (`Articles`)**: do **Khách truy cập** (không cần đăng nhập hoặc đã đăng nhập) đóng góp để chia sẻ trải nghiệm theo 4 khu vực; bài mới luôn vào trạng thái **chờ duyệt** và chỉ hiển thị công khai sau khi `Admin` duyệt; hỗ trợ ủng hộ (**donate**) để đẩy bài viết lên trang đầu (**HOT**).
- **Đánh giá địa điểm (`Reviews`)**: do **Người dùng đã đăng nhập (`User` / `Admin`)** gửi trực tiếp trên trang chi tiết một địa điểm (1–5 sao + nhận xét), **hiển thị ngay không qua duyệt**; mỗi người dùng chỉ có 1 đánh giá cho mỗi địa điểm và có thể sửa/xóa đánh giá của chính mình.

### 1.2. Đầu vào – Đầu ra – Ràng buộc (CLO1)
- **Đầu vào (Inputs)**:
  - Thông tin địa điểm du lịch (do Admin nhập): tên địa điểm, mô tả ngắn, mô tả chi tiết, hình ảnh, loại địa điểm, khu vực (`Nha Trang`, `Bắc Nha Trang`, `Nam Nha Trang`, `Tây Nha Trang`), địa chỉ, giờ mở cửa, giá vé tham khảo.
  - Từ khóa tìm kiếm, bộ lọc theo loại địa điểm và bộ lọc theo 4 khu vực.
  - Thông tin bài viết giới thiệu khu vực do khách đăng: tiêu đề, tóm tắt, nội dung, khu vực, danh mục (tùy chọn), ảnh minh họa (tùy chọn), tên tác giả, email (tùy chọn); và yêu cầu ủng hộ (donate) đẩy bài viết theo 4 mức tiền mô phỏng.
  - Thông tin đánh giá địa điểm do người dùng đã đăng nhập gửi: điểm sao (`1–5`) và nhận xét (tùy chọn).
  - Thông tin tài khoản đăng nhập (`Username` / `Email`, `Password`) và đăng ký.
- **Đầu ra (Outputs)**:
  - Trang chủ giới thiệu tổng quan, ưu tiên hiển thị **bài viết đang boost (`HOT`)** → **địa điểm nổi bật (`IsFeatured`)** → **mới nhất**.
  - Trang danh sách địa điểm và danh sách bài viết cộng đồng có phân trang, lọc theo loại hình và lọc theo 4 khu vực.
  - Trang chi tiết địa điểm đầy đủ nội dung, hình ảnh, **điểm đánh giá trung bình (`AVG(Rating)`)**, danh sách đánh giá công khai (mới nhất trước) và biểu mẫu gửi/sửa đánh giá cho người dùng đã đăng nhập.
  - Trang chi tiết bài viết cộng đồng đầy đủ nội dung, ảnh, thông tin tác giả, nút ủng hộ (donate) và hướng dẫn chuyển khoản mô phỏng.
  - Trang kết quả tìm kiếm (hiển thị kết quả khớp hoặc thông báo không tìm thấy).
  - Khu vực quản trị (`/Admin`) cho phép xem thống kê, quản lý danh mục/địa điểm, duyệt hoặc từ chối bài viết cộng đồng và xác nhận yêu cầu ủng hộ đẩy bài viết.
- **Ràng buộc nghiệp vụ & kỹ thuật**:
  - Sử dụng mô hình **3 bảng lõi (`Users`, `Categories`, `Places`) + 2 bảng mở rộng (`Articles`, `Reviews`)** nhằm giữ nguyên thiết kế lõi theo CLO2 đồng thời tách bạch rạch ròi nghiệp vụ bài viết cộng đồng và đánh giá địa điểm.
  - Chỉ tài khoản có vai trò `Admin` mới được thêm, sửa, xóa địa điểm/danh mục, duyệt hoặc từ chối bài viết cộng đồng và xác nhận ủng hộ.
  - Chỉ tài khoản **đã đăng nhập** mới được gửi, sửa hoặc xóa đánh giá của chính mình trên địa điểm.
  - Mọi dữ liệu nhập từ form phải được kiểm tra hợp lệ ở cả phía trình duyệt (client-side) và máy chủ (server-side).
  - Mật khẩu người dùng bắt buộc phải được băm (hash) an toàn trước khi lưu vào SQL Server, tuyệt đối không lưu văn bản thuần (plaintext).
  - Giao diện đáp ứng (responsive), hiển thị và thao tác tốt trên màn hình điện thoại di động.

### 1.3. Ngoài phạm vi (Out of Scope)
Để tập trung đúng yêu cầu đồ án cá nhân 8 tuần và đảm bảo chất lượng kiểm thử, các tính năng sau **không nằm trong phạm vi**:
- Đặt tour trực tuyến, giỏ hàng và tích hợp cổng thanh toán điện tử thật (chức năng ủng hộ/donate chỉ dừng ở **mô phỏng hướng dẫn chuyển khoản và xác nhận thủ công bởi Admin**, không lưu bảng lịch sử giao dịch riêng).
- Bình luận đa cấp (reply lồng nhau), mạng xã hội người dùng hoặc nhắn tin trực tiếp.
- Tích hợp bản đồ thời gian thực có tính phí API.

### 1.4. Ghi chú về phạm vi mở rộng so với mức tối thiểu của CLO
> **Mở rộng có chủ đích (3 bảng lõi + 2 bảng mở rộng)**:
> - **Vì sao tách thành 5 bảng**: Thiết kế ban đầu nhồi bài khách gửi và điểm đánh giá vào bảng `Places` dẫn đến lẫn lộn hai khái niệm khác nhau (khách thực chất viết **bài viết giới thiệu khu vực**, không phải tạo địa điểm chính thức; còn **đánh giá** là bình luận/chấm điểm gắn lên một địa điểm). Tách riêng 2 bảng `Articles` và `Reviews` giúp chuẩn hóa dữ liệu, loại bỏ các cột `NULL` dư thừa và triệt tiêu mâu thuẫn giữa cờ `IsPublished` và `ApprovalStatus`.
> - **Bảo toàn CLO2**: 3 bảng lõi `Users`, `Categories`, `Places` giữ nguyên vai trò và quan hệ chuẩn; 2 bảng `Articles` và `Reviews` là phần mở rộng có chủ đích theo yêu cầu nghiệp vụ thực tế, không phá vỡ thiết kế lõi.
> - **Bảo toàn CLO1 ("chỉ Admin được thêm/sửa/xóa địa điểm & kiểm duyệt")**: Khách chỉ đăng **bài viết** vào trạng thái chờ duyệt (`Articles.Status = 'pending'`), chỉ hiển thị sau khi `Admin` duyệt (`Status = 'approved'`). Đánh giá (`Reviews`) chỉ cho người dùng đã đăng nhập gửi trên địa điểm đã tồn tại và chỉ được sửa/xóa đánh giá của chính mình.

---

## 2. Tác nhân hệ thống (Actors)

| Mã Actor | Tên tác nhân | Mô tả vai trò | Quyền hạn chính |
|---|---|---|---|
| **ACT-01** | **Khách (Guest)** | Người dùng vãng lai chưa đăng nhập | Xem trang chủ, danh sách & chi tiết địa điểm/bài viết, xem điểm trung bình & danh sách đánh giá, tìm kiếm/lọc theo danh mục & 4 khu vực, đăng bài viết giới thiệu khu vực (chờ duyệt), gửi yêu cầu ủng hộ (donate) bài viết, đăng ký tài khoản, đăng nhập |
| **ACT-02** | **Người dùng (User)** | Tài khoản đã đăng nhập có `Role = 'User'` | Toàn bộ quyền của `Khách`, cộng thêm **gửi đánh giá (1–5 sao + nhận xét) cho địa điểm (hiện ngay)**, **sửa/xóa đánh giá của chính mình**, và đăng xuất; **bị từ chối** khi truy cập `/Admin/*` (HTTP 403) |
| **ACT-03** | **Quản trị viên (Admin)** | Tài khoản đã đăng nhập có `Role = 'Admin'` | Toàn bộ quyền của `Người dùng` + truy cập `/Admin/*` để xem dashboard, CRUD `Categories`/`Places` (gồm chọn khu vực), duyệt/từ chối bài viết cộng đồng (`Articles`) và xác nhận ủng hộ đẩy bài viết **HOT** |

> **Lý do giữ Actor `User` thường**: Ngoài phục vụ kiểm thử phân quyền thực tế (phân biệt chưa đăng nhập `302 → Login` và đã đăng nhập không có quyền Admin `403 → AccessDenied`), `User` là tác nhân chính của nghiệp vụ **đánh giá địa điểm** (`UC-17`, `UC-18`).

---

## 3. Yêu cầu chức năng (Functional Requirements – FR)

| Mã FR | Nhóm | Mô tả yêu cầu chức năng | Tác nhân | Độ ưu tiên |
|---|---|---|---|---|
| **FR-01** | Công khai | Hiển thị trang chủ gồm banner giới thiệu Nha Trang, danh mục nổi bật, **bài viết đang boost (`BoostUntil > now`)**, địa điểm nổi bật (`Places.IsPublished = 1`, `IsFeatured = 1`) và nội dung mới nhất. | Guest, User, Admin | Bắt buộc |
| **FR-02** | Công khai | Hiển thị danh sách địa điểm du lịch công khai (`Places.IsPublished = 1`) có phân trang (mặc định 6–9 địa điểm/trang) và lọc theo `CategoryId`. | Guest, User, Admin | Bắt buộc |
| **FR-03** | Công khai | Hiển thị trang chi tiết địa điểm gồm tên, loại địa điểm, ảnh, địa chỉ, giờ mở cửa, giá vé, mô tả chi tiết, lượt xem và danh sách địa điểm cùng loại. Trả về trang `404` nếu ID/slug không tồn tại hoặc `IsPublished = 0`. | Guest, User, Admin | Bắt buộc |
| **FR-04** | Công khai | Tìm kiếm địa điểm theo từ khóa (khớp trên tên, mô tả ngắn, địa chỉ) và tùy chọn lọc kết hợp theo loại địa điểm và khu vực. Hiển thị thông báo rõ ràng khi không có kết quả. | Guest, User, Admin | Bắt buộc |
| **FR-05** | Tài khoản | Cho phép đăng ký tài khoản mới (kiểm tra trùng `Username`/`Email`, độ dài mật khẩu tối thiểu 6 ký tự, mặc định `Role = 'User'`, hash mật khẩu bằng BCrypt). | Guest | Nên có |
| **FR-06** | Tài khoản | Cho phép đăng nhập bằng `Username` (hoặc `Email`) và mật khẩu; tạo Cookie xác thực chứa Claims (`UserId`, `Username`, `FullName`, `Role`); hỗ trợ `ReturnUrl` cục bộ an toàn. | Guest | Bắt buộc |
| **FR-07** | Tài khoản | Cho phép đăng xuất (xóa Cookie xác thực và chuyển hướng về trang chủ) thông qua HTTP POST có Anti-Forgery Token. | User, Admin | Bắt buộc |
| **FR-08** | Quản trị | Trang Dashboard `/Admin` hiển thị thống kê tổng số địa điểm, số danh mục, số bài viết chờ duyệt, số yêu cầu ủng hộ chờ xác nhận và danh sách nội dung mới cập nhật. | Admin | Bắt buộc |
| **FR-09** | Quản trị | Quản lý danh mục loại địa điểm (`Categories`): xem danh sách, thêm mới, chỉnh sửa, xóa. Không cho phép trùng tên/slug và không cho phép xóa danh mục đang có địa điểm liên kết. | Admin | Bắt buộc |
| **FR-10** | Quản trị | Thêm mới địa điểm du lịch (`Places`) kèm chọn khu vực và upload hình ảnh đại diện (`.jpg`, `.jpeg`, `.png`, `.webp`, tối đa 5MB), kiểm tra đầy đủ dữ liệu đầu vào trước khi lưu. | Admin | Bắt buộc |
| **FR-11** | Quản trị | Chỉnh sửa thông tin địa điểm du lịch: cho phép cập nhật nội dung, đổi loại địa điểm, đổi khu vực, thay ảnh mới hoặc giữ ảnh cũ, bật/tắt `IsFeatured` và `IsPublished`. | Admin | Bắt buộc |
| **FR-12** | Quản trị | Xóa địa điểm du lịch có bước xác nhận trước khi thực hiện (POST + Anti-Forgery Token) và xóa tệp ảnh upload cục bộ tương ứng nếu có. | Admin | Bắt buộc |
| **FR-13** | Bài viết *(Mở rộng)* | Khách đăng **bài viết giới thiệu khu vực** (`Articles`, không bắt buộc đăng nhập) gồm tiêu đề, tóm tắt (tùy chọn), nội dung, ảnh (tùy chọn), khu vực (1 trong 4 khu vực), danh mục (tùy chọn), tên tác giả và email (tùy chọn). Bài tạo mới luôn có `Status = 'pending'` và **chưa hiển thị công khai**. | Guest, User, Admin | Mở rộng |
| **FR-14** | Quản trị *(Mở rộng)* | Admin xem danh sách **bài viết** chờ duyệt (`Articles.Status = 'pending'`) và thực hiện **Duyệt** (`Status = 'approved'`, hiển thị công khai ngay) hoặc **Từ chối** (`Status = 'rejected'`, tiếp tục ẩn). | Admin | Mở rộng |
| **FR-15** | Bài viết *(Mở rộng)* | Khách xem một **bài viết** đang công khai (`Articles.Status = 'approved'`) và gửi yêu cầu ủng hộ (donate) theo 4 mức tiền mô phỏng (`30.000đ` = 7 ngày, `50.000đ` = 15 ngày, `100.000đ` = 30 ngày, `200.000đ` = 60 ngày). Hệ thống hiển thị hướng dẫn chuyển khoản mô phỏng và lưu yêu cầu chờ xác nhận vào `IMemoryCache` (TTL 24h). | Guest, User, Admin | Mở rộng |
| **FR-16** | Quản trị *(Mở rộng)* | Admin xem danh sách yêu cầu ủng hộ đang chờ và bấm xác nhận đã nhận tiền; hệ thống cộng dồn `Articles.DonationTotal` và đặt `Articles.BoostUntil = max(now, BoostUntil) + N ngày` tương ứng mức tiền. | Admin | Mở rộng |
| **FR-17** | Công khai & Quản trị *(Mở rộng)* | Phân loại địa điểm (`Places`) và bài viết (`Articles`) theo 4 khu vực: `Nha Trang` (`nha-trang`), `Bắc Nha Trang` (`bac-nha-trang`), `Nam Nha Trang` (`nam-nha-trang`), `Tây Nha Trang` (`tay-nha-trang`). Cho phép lọc danh sách theo khu vực (tham số không hợp lệ fallback về tất cả). | Guest, User, Admin | Mở rộng |
| **FR-18** | Công khai *(Mở rộng)* | Trang chủ ưu tiên hiển thị **bài viết đang boost** (`Articles.BoostUntil > now` kèm nhãn **HOT**), tiếp theo là **địa điểm nổi bật** (`Places.IsFeatured = 1`) và nội dung **mới nhất**. Khi hết hạn boost, bài viết tự trở lại thứ tự thông thường. | Guest, User, Admin | Mở rộng |
| **FR-19** | Đánh giá *(Mở rộng)* | Người dùng **đã đăng nhập** gửi **đánh giá** (`Reviews`: `Rating` 1–5 sao + `Comment` tùy chọn tối đa 1000 ký tự) cho một địa điểm công khai; đánh giá **hiển thị ngay không qua duyệt**. Mỗi người dùng chỉ có 1 đánh giá cho mỗi địa điểm (gửi lại sẽ cập nhật bản ghi cũ) và được sửa hoặc xóa đánh giá của chính mình. | User, Admin | Mở rộng |
| **FR-20** | Công khai *(Mở rộng)* | Hiển thị **điểm đánh giá trung bình (`AVG(Rating)`)**, tổng số lượt đánh giá và danh sách đánh giá công khai (sắp xếp mới nhất trước) trên trang chi tiết địa điểm. | Guest, User, Admin | Mở rộng |

---

## 4. Yêu cầu phi chức năng (Non-Functional Requirements – NFR)

| Mã NFR | Tiêu chí | Yêu cầu cụ thể & cách kiểm chứng | Liên kết CLO |
|---|---|---|---|
| **NFR-01** | **Phân quyền (Authorization)** | Toàn bộ route `/Admin/*` chỉ cho phép `Admin` (chưa đăng nhập → 302 `/Account/Login`; vai trò `User` → 403 `/Account/AccessDenied`). Các thao tác gửi/sửa/xóa đánh giá yêu cầu `[Authorize]` (đã đăng nhập) và kiểm tra quyền sở hữu `Review.UserId == currentUserId`. | CLO1, CLO3, CLO4 |
| **NFR-02** | **Bảo vệ mật khẩu** | Mật khẩu băm bằng **BCrypt** (work factor ≥ 12) với salt ngẫu nhiên; kiểm tra trực tiếp trong bảng `Users` trên SQL Server không thấy mật khẩu gốc. | CLO1, CLO3 |
| **NFR-03** | **Chống tấn công web cơ bản** | Chống CSRF (Anti-Forgery Token trên mọi form POST), chống XSS (Razor HTML-encode mặc định cho cả bài viết cộng đồng và nhận xét đánh giá), chống SQL Injection (EF Core LINQ tham số hóa), kiểm soát upload ảnh (extension, MIME, magic bytes, dung lượng ≤ 5MB, đổi tên GUID). | CLO1, CLO3 |
| **NFR-04** | **Kiểm tra dữ liệu đầu vào** | Mọi form sử dụng ViewModel kèm DataAnnotations (`[Required]`, `[StringLength]`, `[EmailAddress]`, `[Range(1, 5)]`) và kiểm tra `ModelState.IsValid` ở Controller; hiển thị thông báo lỗi rõ ràng bằng tiếng Việt. | CLO1, CLO3 |
| **NFR-05** | **Giao diện Responsive** | Hiển thị chuẩn, không vỡ bố cục, không cuộn ngang trên màn hình mobile `375px` (iPhone SE), tablet `768px` và desktop `1280px+` (Bootstrap 5). | CLO1, CLO2 |
| **NFR-06** | **Hỗ trợ tiếng Việt Unicode** | Toàn bộ cột văn bản trong SQL Server dùng `NVARCHAR`, giao diện UTF-8, tìm kiếm và hiển thị dấu tiếng Việt chính xác. | CLO1, CLO2 |
| **NFR-07** | **Hiệu năng cơ bản** | Trang danh sách có phân trang và dùng `AsNoTracking()` cho truy vấn chỉ đọc; thời gian phản hồi cục bộ < 500ms với dữ liệu mẫu (15–50 địa điểm). | CLO3 |
| **NFR-08** | **Khả năng bảo trì & cài đặt** | Tổ chức rõ ràng theo MVC (Controller/View/Model/Service/Data), có EF Core Migrations + Seed Data giúp cài mới và chạy trong < 5 phút theo hướng dẫn ở `README.md`. | CLO2, CLO3, CLO4 |
| **NFR-09** | **Chống brute-force & ghi log** | Đăng nhập sai 5 lần liên tiếp → khóa tạm 15 phút (`IMemoryCache`) kết hợp ASP.NET Core RateLimiter cho `POST /Account/Login`; ghi `ILogger` cho đăng nhập thất bại và thao tác nhạy cảm (tạo/sửa/xóa/duyệt bài/xác nhận donate/đánh giá), không log mật khẩu. | CLO1, CLO3 |
| **NFR-10** | **Chống spam bài viết cộng đồng** | Áp dụng rate limit cho `POST` đăng bài viết ở mức **3 bài / 10 phút / IP** (ASP.NET Core RateLimiter) để tránh làm ngập hàng đợi chờ duyệt; vượt ngưỡng trả HTTP `429 Too Many Requests` và ghi log `Warning`. | CLO1, CLO3 *(Mở rộng)* |
| **NFR-11** | **Rate limit cho form donate** | Áp dụng ASP.NET Core RateLimiter policy riêng cho `POST` gửi yêu cầu ủng hộ bài viết theo IP; vượt ngưỡng trả HTTP `429 Too Many Requests` và ghi log `Warning`. | CLO1, CLO3 *(Mở rộng)* |
| **NFR-12** | **Rate limit & chống spam đánh giá** | Áp dụng giới hạn tốc độ gửi/cập nhật đánh giá ở mức **10 lần / 10 phút / user + IP** kết hợp ràng buộc duy nhất `UQ_Reviews_Place_User` (1 đánh giá/user/địa điểm) để chống spam điểm sao; vượt ngưỡng trả HTTP `429 Too Many Requests` và ghi log `Warning`. | CLO1, CLO3 *(Mở rộng)* |

---

## 5. Danh sách Use Case tổng hợp

| Mã UC | Tên Use Case | Tác nhân | FR liên quan |
|---|---|---|---|
| **UC-01** | Xem trang chủ (ưu tiên bài viết HOT → địa điểm nổi bật → mới nhất) | Guest, User, Admin | FR-01, FR-18 |
| **UC-02** | Xem danh sách địa điểm, lọc theo loại & 4 khu vực | Guest, User, Admin | FR-02, FR-17 |
| **UC-03** | Xem chi tiết địa điểm du lịch (kèm điểm trung bình & đánh giá) | Guest, User, Admin | FR-03, FR-20 |
| **UC-04** | Tìm kiếm địa điểm du lịch | Guest, User, Admin | FR-04, FR-17 |
| **UC-05** | Đăng ký tài khoản người dùng | Guest | FR-05 |
| **UC-06** | Đăng nhập hệ thống | Guest | FR-06 |
| **UC-07** | Đăng xuất hệ thống | User, Admin | FR-07 |
| **UC-08** | Xem bảng điều khiển quản trị (Dashboard) | Admin | FR-08 |
| **UC-09** | Quản lý danh mục loại địa điểm (CRUD Categories) | Admin | FR-09 |
| **UC-10** | Thêm mới địa điểm du lịch (kèm chọn khu vực & upload ảnh) | Admin | FR-10, FR-17 |
| **UC-11** | Chỉnh sửa địa điểm du lịch | Admin | FR-11, FR-17 |
| **UC-12** | Xóa địa điểm du lịch | Admin | FR-12 |
| **UC-13** | Khách đăng bài viết giới thiệu khu vực *(chờ duyệt)* | Guest, User, Admin | FR-13, FR-17 |
| **UC-14** | Admin duyệt / từ chối bài viết | Admin | FR-14 |
| **UC-15** | Khách ủng hộ (donate) bài viết | Guest, User, Admin | FR-15 |
| **UC-16** | Admin xác nhận ủng hộ và đẩy bài viết HOT | Admin | FR-16, FR-18 |
| **UC-17** | Người dùng gửi đánh giá địa điểm *(hiện ngay)* | User, Admin | FR-19, FR-20 |
| **UC-18** | Người dùng sửa / xóa đánh giá của mình | User, Admin | FR-19, FR-20 |

*(Chi tiết luồng chính, luồng thay thế, tiền/hậu điều kiện và sơ đồ Mermaid được trình bày tại [docs/04-use-case.md](04-use-case.md).)*

---

## 6. Ma trận truy vết (CLO ↔ Yêu cầu ↔ Use Case ↔ Test Case)

> Tổng số test case: **46** (`TC-01..TC-28` cốt lõi CLO + `TC-29..TC-38` cho bài viết cộng đồng, donate & 4 khu vực + `TC-39..TC-46` cho đánh giá địa điểm). Hệ thống giữ nguyên **3 bảng lõi** theo CLO2 và bổ sung **2 bảng mở rộng có chủ đích** (`Articles`, `Reviews`) để tách bạch nghiệp vụ, không phá vỡ thiết kế lõi.

| Chuẩn đầu ra (CLO) | Nội dung cốt lõi cần chứng minh | FR / NFR liên quan | Use Case | Test Case kiểm chứng | Tài liệu / Minh chứng |
|---|---|---|---|---|---|
| **CLO1** | Website giới thiệu địa điểm + quản trị; dữ liệu nhập hợp lệ; chỉ Admin CRUD địa điểm/danh mục & duyệt bài viết; người dùng đăng nhập đánh giá địa điểm; mật khẩu được bảo vệ; dùng tốt trên điện thoại | FR-01..FR-20; NFR-01, NFR-02, NFR-04, NFR-05, NFR-06, NFR-10..NFR-12 | UC-01..UC-18 | Xem/tìm/lọc: TC-06..TC-11, TC-37, TC-38, TC-45; Validation & bất biến: TC-04, TC-14, TC-28, TC-30, TC-35, TC-41, TC-42; Phân quyền: TC-19, TC-20, TC-29, TC-33, TC-34, TC-36, TC-39, TC-43; Mật khẩu: TC-22; Mobile: TC-06 | `docs/01`, `docs/03`, `docs/06`, giao diện responsive thực tế |
| **CLO2** | Mô hình MVC; CSDL SQL Server gồm **3 bảng lõi** (`Users`, `Categories`, `Places`) theo yêu cầu CLO2 + **2 bảng mở rộng có chủ đích** (`Articles`, `Reviews`) cho bài viết cộng đồng và đánh giá địa điểm (không phá vỡ thiết kế lõi); sơ đồ Use Case, ERD; giao diện trang chủ, chi tiết, tìm kiếm, quản trị | FR-01..FR-04, FR-08..FR-20; NFR-06 (Unicode), NFR-08 (bảo trì/cài đặt) | UC-01..UC-04, UC-08..UC-18 | TC-06..TC-12, TC-13, TC-16..TC-18, TC-25, TC-28, TC-29, TC-33..TC-45 | `docs/02` (ERD 5 bảng), `docs/03` (MVC), `docs/04` (Use Case), Migrations SQL Server |
| **CLO3** | Cài đặt chạy được trên máy; test case cho đăng nhập, xem, tìm kiếm, thêm/sửa/xóa, dữ liệu nhập sai, truy cập trái phép, luồng bài viết/donate/khu vực/đánh giá; sửa lỗi sau kiểm thử; hướng dẫn cài đặt & sử dụng | NFR-01..NFR-12 | UC-01..UC-18 | Toàn bộ TC-01..TC-46. Bảo mật web & chống spam: TC-12, TC-15, TC-21, TC-23, TC-24, TC-26, TC-27, TC-31, TC-32, TC-39, TC-43, TC-44, TC-46 | `docs/06-ke-hoach-kiem-thu.md`, `README.md`, nhật ký sửa lỗi (Issue/PR) |
| **CLO4** | Git/GitHub; báo cáo hàng tuần; tự phân chia công việc theo tuần; demo + phản biện MVC, CSDL 3 bảng lõi + 2 bảng mở rộng (giải trình rõ lý do tách bảng), phân quyền | NFR-01 (phân quyền), NFR-02 (mật khẩu), NFR-08 (bảo trì) | Toàn bộ (demo UC-03, UC-04, UC-06, UC-10, UC-12..UC-18) | Demo: TC-01, TC-10, TC-19, TC-20, TC-22, TC-29, TC-33, TC-35, TC-36, TC-37, TC-38, TC-40, TC-42, TC-45; minh chứng: lịch sử commit/PR, kết quả review & test run | `docs/05`, `docs/07`, GitHub PRs, slide & báo cáo |

### Truy vết chi tiết theo từng Use Case ↔ FR/NFR ↔ Test Case

| Use Case | FR | NFR | Test Case liên quan (xem [docs/06-ke-hoach-kiem-thu.md](06-ke-hoach-kiem-thu.md)) |
|---|---|---|---|
| UC-01 (Xem trang chủ) | FR-01, FR-18 | NFR-05, NFR-06, NFR-07 | TC-06 (trang chủ ưu tiên bài viết HOT → địa điểm Featured → mới nhất & responsive mobile), TC-37 (ưu tiên bài viết HOT & hết hạn boost) |
| UC-02 (Danh sách, lọc loại & khu vực) | FR-02, FR-17 | NFR-05, NFR-07 | TC-07 (lọc loại & phân trang), TC-38 (lọc 4 khu vực & fallback) |
| UC-03 (Xem chi tiết địa điểm) | FR-03, FR-20 | NFR-03 (XSS) | TC-08 (chi tiết hợp lệ), TC-09 (404), TC-24 (Stored XSS hiển thị đã encode), TC-45 (điểm trung bình & danh sách đánh giá) |
| UC-04 (Tìm kiếm) | FR-04, FR-17 | NFR-03, NFR-06 | TC-10 (có kết quả), TC-11 (không kết quả), TC-12 (XSS/SQLi ô tìm kiếm), TC-38 (kết hợp lọc khu vực) |
| UC-05 (Đăng ký) | FR-05 | NFR-02, NFR-04 | TC-05 (hợp lệ & trùng username/email), TC-22 (hash BCrypt) |
| UC-06 (Đăng nhập) | FR-06 | NFR-02, NFR-03, NFR-09 | TC-01, TC-02, TC-03, TC-04, TC-23 (SQLi login), TC-26 (Open Redirect & khóa tạm) |
| UC-07 (Đăng xuất) | FR-07 | NFR-03 (CSRF) | TC-02 (đăng xuất xóa cookie) |
| UC-08 (Dashboard Admin) | FR-08 | NFR-01 | TC-25 (số liệu đúng), TC-19 (chưa login), TC-20 (User thường) |
| UC-09 (Quản lý Categories) | FR-09 | NFR-01, NFR-04 | TC-18 (CRUD, trùng tên, chặn xóa) |
| UC-10 (Thêm địa điểm) | FR-10, FR-17 | NFR-01, NFR-03, NFR-04 | TC-13, TC-14 (nhập sai), TC-15 (upload sai/>5MB), TC-21 (thiếu CSRF), TC-24 (XSS), TC-27 (Overposting) |
| UC-11 (Sửa địa điểm) | FR-11, FR-17 | NFR-01, NFR-03, NFR-04 | TC-16 (sửa hợp lệ), TC-28 (sửa dữ liệu sai không ghi đè) |
| UC-12 (Xóa địa điểm) | FR-12 | NFR-01, NFR-03 | TC-17 (xóa thành công), TC-21 (xóa thiếu CSRF) |
| UC-13 (Khách đăng bài viết khu vực) | FR-13, FR-17 | NFR-03, NFR-04, NFR-10 | TC-29 (gửi hợp lệ → `Status = pending`, ẩn), TC-30 (thiếu trường / dữ liệu sai), TC-31 (XSS bị encode), TC-32 (spam vượt 3 bài/10 phút/IP → 429) |
| UC-14 (Admin duyệt/từ chối bài viết) | FR-14 | NFR-01, NFR-03, NFR-09 | TC-33 (duyệt → `Status = approved`, hiện công khai), TC-34 (từ chối → `Status = rejected`, giữ ẩn & 404) |
| UC-15 (Khách ủng hộ/donate bài viết) | FR-15 | NFR-03, NFR-04, NFR-11 | TC-35 (gửi yêu cầu 50.000đ cho bài viết → hướng dẫn chuyển khoản & vào danh sách chờ Admin) |
| UC-16 (Admin xác nhận ủng hộ & đẩy bài viết) | FR-16, FR-18 | NFR-01, NFR-03, NFR-09 | TC-36 (cộng `Articles.DonationTotal`, đặt `BoostUntil = now + 15 ngày`), TC-37 (hiển thị đầu trang chủ kèm badge HOT & hết hạn) |
| UC-17 (Người dùng gửi đánh giá địa điểm) | FR-19, FR-20 | NFR-01, NFR-03, NFR-04, NFR-12 | TC-39 (chưa đăng nhập → 302 Login), TC-40 (gửi hợp lệ → hiện ngay), TC-41 (Rating ngoài 1..5 → lỗi), TC-42 (gửi lần 2 = cập nhật), TC-44 (XSS bị encode), TC-45 (tính đúng AVG), TC-46 (rate limit 10/10 phút → 429) |
| UC-18 (Người dùng sửa / xóa đánh giá của mình) | FR-19, FR-20 | NFR-01, NFR-03, NFR-04 | TC-42 (cập nhật đánh giá cũ không tạo mới), TC-43 (sửa đánh giá của mình OK; sửa của người khác → 403/404), TC-45 (cập nhật lại điểm trung bình) |

### Truy vết NFR ↔ Test Case

| NFR | Test Case |
|---|---|
| NFR-01 Phân quyền | TC-19, TC-20, TC-25, TC-33, TC-34, TC-36, TC-39, TC-43 |
| NFR-02 Bảo vệ mật khẩu | TC-05, TC-22 |
| NFR-03 Chống tấn công web (CSRF/XSS/SQLi/Upload/Open Redirect/Overposting) | TC-12, TC-15, TC-21, TC-23, TC-24, TC-26, TC-27, TC-31, TC-44 |
| NFR-04 Kiểm tra dữ liệu đầu vào | TC-04, TC-05, TC-14, TC-18, TC-28, TC-30, TC-35, TC-38, TC-41 |
| NFR-05 Responsive | TC-06, TC-07 |
| NFR-06 Unicode tiếng Việt | TC-10, TC-13, TC-29, TC-40 |
| NFR-07 Hiệu năng cơ bản | TC-07 (phân trang), TC-37, TC-38 |
| NFR-08 Bảo trì & cài đặt | Clean-install dry run Tuần 8 |
| NFR-09 Chống brute-force & ghi log | TC-26, TC-33, TC-34, TC-36 |
| NFR-10 Chống spam bài viết cộng đồng | TC-32 |
| NFR-11 Rate limit cho form donate | TC-35 |
| NFR-12 Rate limit & chống spam đánh giá | TC-42, TC-46 |
