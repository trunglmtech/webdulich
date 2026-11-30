# 06. Kế Hoạch Kiểm Thử & Bộ Test Case Mẫu

Tài liệu xác định chiến lược kiểm thử, môi trường kiểm thử và **46 Test Case chi tiết (`TC-01` đến `TC-46`)** *(gồm 28 Test Case cốt lõi CLO `TC-01..TC-28`, 10 Test Case cho bài viết cộng đồng, donate đẩy bài HOT & lọc 4 khu vực `TC-29..TC-38`, và 8 Test Case cho đánh giá địa điểm `TC-39..TC-46`)* phủ đầy đủ các kịch bản tích cực (**Positive**), tiêu cực (**Negative**) và bảo mật/phân quyền (**Security**) nhằm đáp ứng chuẩn đầu ra **CLO1** và **CLO3**.

---

## 1. Chiến lược & Phạm vi kiểm thử

### 1.1. Các cấp độ kiểm thử áp dụng
1. **Kiểm thử đơn vị (Unit Test – xUnit)**: Kiểm tra logic nghiệp vụ cốt lõi không phụ thuộc UI (`BcryptPasswordHashService`, `VietnameseSlugService`, `LocalFileUploadService`, `PlaceService`, `CategoryService`, `ArticleService`, `ReviewService`, `DonationService`, `RegionLabels`).
2. **Kiểm thử tích hợp (Integration Test – `WebApplicationFactory`)**: Kiểm tra HTTP status code của phân quyền (`/Admin` trả 302 khi chưa login, 403 khi là `User`; `/Reviews/Submit` trả 302 khi chưa login), kiểm tra Anti-Forgery Token, rate limit (`429`) cho đăng nhập/đăng bài viết/đánh giá/donate và truy vấn EF Core.
3. **Kiểm thử hệ thống thủ công (Manual End-to-End & Responsive Test)**: Thực thi trực tiếp toàn bộ **46 Test Case** trên trình duyệt Desktop (`1366x768`) và Mobile viewport (`375x667`).

### 1.2. Môi trường & Dữ liệu kiểm thử chuẩn
- **Ứng dụng**: ASP.NET Core 8.0 MVC chạy cục bộ (`https://localhost:<port>`).
- **CSDL**: SQL Server LocalDB/Express đã chạy Migration với mô hình **5 bảng** (**3 bảng lõi** `Users`, `Categories`, `Places` + **2 bảng mở rộng** `Articles`, `Reviews`) và Seed Data:
  - Tài khoản Admin: `admin` / mật khẩu mẫu đã cấu hình khi seed (`Role = Admin`, `IsActive = 1`).
  - Tài khoản User thường: `user01` / mật khẩu mẫu (`Role = User`, `IsActive = 1`).
  - Tài khoản bị khóa (tạo cho test): `lockeduser` (`Role = User`, `IsActive = 0`).
  - Tối thiểu 5 danh mục (`Categories`) và 12 địa điểm (`Places`) phân bổ đủ cả 4 khu vực (`nha-trang`, `bac-nha-trang`, `nam-nha-trang`, `tay-nha-trang`), trong đó có ít nhất 1 danh mục trống (chưa có địa điểm) để test xóa danh mục.
  - Bảng mức ủng hộ mô phỏng: `30.000đ` = 7 ngày, `50.000đ` = 15 ngày, `100.000đ` = 30 ngày, `200.000đ` = 60 ngày.
- **Tệp ảnh chuẩn bị sẵn**:
  - `valid-ponagar.jpg` (ảnh JPEG hợp lệ, ~500KB).
  - `valid-honmun.png` (ảnh PNG hợp lệ, ~800KB).
  - `fake-script.exe` và `fake-image.jpg` (tệp `.txt` đổi đuôi thành `.jpg` để test magic bytes).
  - `oversize-image.jpg` (ảnh JPEG hợp lệ nhưng dung lượng > 5MB, ví dụ 6.2MB).

---

## 2. Bảng Test Case chi tiết (`TC-01` .. `TC-46`)

### Nhóm A: Đăng nhập, Đăng ký & Đăng xuất

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-01** | Đăng nhập bằng tài khoản `Admin` hợp lệ | Positive | 1. Mở `/Account/Login`.<br>2. Nhập thông tin Admin và nhấn **Đăng nhập**. | `Username`: `admin`<br>`Password`: *(mật khẩu Admin hợp lệ)* | Đăng nhập thành công, cấp Cookie `NhaTrangTravel.Auth` (`HttpOnly`), chuyển hướng vào `/Admin/Dashboard`, hiển thị tên Admin trên thanh điều hướng. |
| **TC-02** | Đăng nhập bằng tài khoản `User` thường & Đăng xuất | Positive | 1. Mở `/Account/Login`, đăng nhập bằng `user01`.<br>2. Kiểm tra chuyển hướng.<br>3. Nhấn nút **Đăng xuất** (POST). | `Username`: `user01`<br>`Password`: *(mật khẩu User hợp lệ)* | Chuyển hướng về trang chủ `/`, không hiển thị menu Quản trị. Khi nhấn Đăng xuất, Cookie bị xóa, giao diện trở về trạng thái chưa đăng nhập. |
| **TC-03** | Đăng nhập sai mật khẩu hoặc sai tên đăng nhập / tài khoản bị khóa | Negative | 1. Mở `/Account/Login`.<br>2. Lần lượt thử: đúng `admin` + sai mật khẩu; username không tồn tại; tài khoản `lockeduser`. | 1) `admin` / `SaiMatKhau123`<br>2) `khongtontai` / `123456`<br>3) `lockeduser` / *(đúng pass)* | Không đăng nhập được, không cấp Cookie. Trường hợp (1) & (2) hiển thị thông báo chung *"Tên đăng nhập hoặc mật khẩu không đúng."*; trường hợp (3) báo tài khoản đang bị vô hiệu hóa. |
| **TC-04** | Đăng nhập bỏ trống trường bắt buộc | Negative | 1. Mở `/Account/Login`.<br>2. Để trống `Username` và/hoặc `Password`, nhấn **Đăng nhập**. | `Username`: `""`<br>`Password`: `""` | Hệ thống không gửi request thành công (hoặc server trả lỗi `ModelState`), hiển thị lỗi validation tiếng Việt ngay dưới từng ô nhập. |
| **TC-05** | Đăng ký tài khoản mới (hợp lệ & trùng lặp) | Positive / Negative | 1. Mở `/Account/Register`, nhập thông tin hợp lệ và gửi.<br>2. Lặp lại với `Username` hoặc `Email` đã tồn tại.<br>3. Thử nhập `ConfirmPassword` không khớp. | Hợp lệ: `newuser02`, `newuser02@test.local`, `Pass@123`<br>Trùng: `user01` | (1) Tạo tài khoản thành công với `Role = 'User'`, chuyển tới `/Account/Login`.<br>(2) Báo lỗi trùng Username/Email.<br>(3) Báo lỗi mật khẩu xác nhận không khớp. |

---

### Nhóm B: Xem trang chủ, danh sách & chi tiết địa điểm (Công khai)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-06** | Xem trang chủ trên Desktop & Mobile responsive (đúng thứ tự ưu tiên Bài viết HOT → Địa điểm nổi bật → Mới nhất) | Positive | 1. Đảm bảo có cả **bài viết đang boost** thuộc `Articles` (`Status = 'approved'`, `BoostUntil > now` — không có `IsPublished`/`ApprovalStatus`) và **địa điểm nổi bật** thuộc `Places` (`IsPublished = true`, `IsFeatured = true`).<br>2. Mở `/` trên trình duyệt Desktop (`1366px`).<br>3. Mở DevTools chuyển sang iPhone SE (`375x667`), kiểm tra menu hamburger, thẻ nội dung và cuộn trang. | Bài viết `Articles` (`Status = 'approved'`, `BoostUntil > now`), địa điểm `Places` (`IsPublished = true`, `IsFeatured = true`) và nội dung mới nhất | Hiển thị đầy đủ banner, danh mục, **bài viết đang boost** (`Articles.Status = 'approved'` và `BoostUntil > now`, kèm badge **HOT**) ưu tiên trước **địa điểm nổi bật** (`Places.IsPublished = true`, `IsFeatured = true`) rồi tới mới nhất (`CreatedAt DESC`). Trên `375px`: thẻ xếp 1 cột gọn gàng, không vỡ layout, không có thanh cuộn ngang. |
| **TC-07** | Xem danh sách địa điểm, lọc theo loại và phân trang | Positive | 1. Mở `/Places`.<br>2. Nhấn chuyển sang trang 2.<br>3. Chọn lọc theo danh mục *Biển & Đảo*. | `page = 2`<br>`categoryId = 1` (*Biển & Đảo*) | Hiển thị đúng số lượng mục/trang (chỉ gồm địa điểm `IsPublished = true`); khi lọc chỉ hiển thị địa điểm thuộc *Biển & Đảo*; thanh phân trang hiển thị đúng trạng thái trang hiện tại. |
| **TC-08** | Xem chi tiết địa điểm hợp lệ | Positive | 1. Từ `/Places`, nhấn **Xem chi tiết** một địa điểm (vd: *Tháp Bà Ponagar*).<br>2. Ghi nhận `ViewCount` trước và sau khi tải lại trang. | `id` hợp lệ của địa điểm đang `IsPublished = true` | Hiển thị đầy đủ tên, loại địa điểm, ảnh, địa chỉ, giờ mở cửa, giá vé, mô tả chi tiết và tối đa 3 địa điểm cùng loại. `ViewCount` tăng thêm 1. |
| **TC-09** | Truy cập chi tiết địa điểm không tồn tại hoặc chưa xuất bản | Negative | 1. Nhập trực tiếp URL `/Places/Details/999999`.<br>2. Nhập URL chi tiết của 1 địa điểm có `IsPublished = false`. | `id = 999999`, `id = <draftId>` | Trả về HTTP `404 Not Found` kèm trang thông báo thân thiện và nút quay lại danh sách, không hiển thị màn hình lỗi exception. |

---

### Nhóm C: Tìm kiếm địa điểm

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-10** | Tìm kiếm có kết quả (từ khóa tiếng Việt & kết hợp lọc danh mục) | Positive | 1. Nhập từ khóa `Ponagar` vào ô tìm kiếm và nhấn **Tìm kiếm**.<br>2. Nhập `Hòn` và chọn danh mục *Biển & Đảo*. | `keyword = "Ponagar"`<br>`keyword = "Hòn"`, `categoryId = 1` | Trả về danh sách khớp chính xác, giữ nguyên từ khóa trong ô tìm kiếm và hiển thị tổng số kết quả tìm được. |
| **TC-11** | Tìm kiếm không có kết quả & từ khóa chỉ gồm khoảng trắng | Negative | 1. Nhập `xyz_khong_ton_tai_999` và tìm kiếm.<br>2. Nhập `"    "` (khoảng trắng) và tìm kiếm. | `keyword = "xyz_khong_ton_tai_999"`<br>`keyword = "    "` | (1) Hiển thị trạng thái rỗng thân thiện *"Không tìm thấy địa điểm nào..."* kèm nút xóa bộ lọc.<br>(2) Xem như không lọc từ khóa, hiển thị lại danh sách địa điểm công khai. |
| **TC-12** | Tìm kiếm chứa ký tự đặc biệt / payload XSS & SQLi | Security | 1. Nhập payload vào ô tìm kiếm trên `/Places` và nhấn **Tìm kiếm**. | `keyword = "<script>alert(1)</script>"`<br>và `keyword = "' OR 1=1 --"` | Không thực thi JavaScript (`alert` không bật lên, chuỗi bị HTML-encode khi hiển thị lại), không phát sinh lỗi SQL và không trả toàn bộ dữ liệu bất thường. |

---

### Nhóm D: Quản trị nội dung (CRUD Places & Categories – Admin)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-13** | Admin thêm mới địa điểm hợp lệ kèm upload ảnh | Positive | 1. Đăng nhập `admin`, vào `/Admin/Places/Create`.<br>2. Nhập đầy đủ thông tin hợp lệ, chọn ảnh `valid-ponagar.jpg` và nhấn **Lưu**. | `Name`: `"Đảo Bình Ba"`, `CategoryId`: *Biển & Đảo*, `Summary`, `Description`, `Address`, `ImageFile`: `valid-ponagar.jpg` | Lưu thành công vào bảng `Places` với `CreatedByUserId = admin.Id`; tệp ảnh được lưu bằng tên GUID trong `wwwroot/uploads/places/`; hiển thị ngay trên `/Admin/Places` và `/Places`. |
| **TC-14** | Admin thêm địa điểm với dữ liệu nhập sai / thiếu | Negative | 1. Vào `/Admin/Places/Create`.<br>2. Để trống `Name`, `Summary`, `Description`, `Address` hoặc nhập `Name` > 150 ký tự, không chọn danh mục.<br>3. Nhấn **Lưu**. | Dữ liệu rỗng / vượt giới hạn độ dài / `CategoryId = 0` | Chặn lưu xuống CSDL, giữ lại các giá trị đã nhập hợp lệ và hiển thị đầy đủ thông báo lỗi tiếng Việt tương ứng từng trường. |
| **TC-15** | Admin upload ảnh sai định dạng, giả đuôi hoặc vượt quá 5MB | Negative / Security | 1. Vào `/Admin/Places/Create`, nhập đủ thông tin chữ.<br>2. Lần lượt tải lên: `fake-script.exe`, `fake-image.jpg` (file text đổi đuôi), `oversize-image.jpg` (6.2MB). | `ImageFile`: 3 tệp không hợp lệ như mô tả | Cả 3 trường hợp đều bị `LocalFileUploadService` từ chối; không có tệp nào được ghi vào `wwwroot/uploads/places/`; hiển thị thông báo lỗi rõ ràng ở trường ảnh. |
| **TC-16** | Admin chỉnh sửa địa điểm (giữ ảnh cũ & thay ảnh mới) | Positive | 1. Vào `/Admin/Places/Edit/{id}`.<br>2. Lần 1: sửa `TicketPrice` và không chọn ảnh mới → nhấn **Cập nhật**.<br>3. Lần 2: chọn `valid-honmun.png` → nhấn **Cập nhật**. | Lần 1: `TicketPrice = "50.000 VNĐ"`<br>Lần 2: `ImageFile = valid-honmun.png` | Lần 1: cập nhật giá vé, giữ nguyên ảnh cũ, cập nhật `UpdatedAt`.<br>Lần 2: lưu ảnh mới, hiển thị ảnh mới ở trang chi tiết và xóa tệp ảnh upload cũ không còn dùng. |
| **TC-17** | Admin xóa địa điểm du lịch | Positive | 1. Vào `/Admin/Places`, nhấn **Xóa** ở địa điểm vừa tạo ở TC-13.<br>2. Trên trang xác nhận, nhấn **Xác nhận xóa**. | `id` của địa điểm `"Đảo Bình Ba"` | Địa điểm bị xóa khỏi bảng `Places`, tệp ảnh upload tương ứng bị xóa khỏi ổ đĩa, chuyển hướng về `/Admin/Places` kèm thông báo xóa thành công; truy cập lại chi tiết trả 404. |
| **TC-18** | Admin CRUD Danh mục (thêm, trùng tên, sửa, chặn xóa khi còn địa điểm) | Positive / Negative | 1. Vào `/Admin/Categories`, thêm danh mục mới `"Du lịch tâm linh"`.<br>2. Thử thêm lần nữa cùng tên `"Du lịch tâm linh"`.<br>3. Sửa tên thành `"Tâm linh & Kiến trúc"` và xóa danh mục trống đó.<br>4. Thử xóa danh mục *Biển & Đảo* (đang có địa điểm). | Tên mới, tên trùng, danh mục trống và danh mục đang có bản ghi `Places` | (1) Thêm thành công.<br>(2) Báo lỗi trùng tên.<br>(3) Sửa & xóa danh mục trống thành công.<br>(4) Chặn xóa *Biển & Đảo*, hiển thị thông báo rõ ràng không văng lỗi SQL. |

---

### Nhóm E: Phân quyền & Bảo mật nâng cao (Security)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-19** | Khách chưa đăng nhập truy cập trái phép vào khu vực `/Admin` | Security | 1. Đảm bảo đã đăng xuất (hoặc mở trình duyệt ẩn danh).<br>2. Truy cập lần lượt `/Admin`, `/Admin/Places`, `/Admin/Places/Create`, `/Admin/Categories`. | Không có Cookie đăng nhập | Tất cả các URL đều bị chặn (HTTP `302`) và tự động chuyển hướng sang `/Account/Login?ReturnUrl=...`. Không lộ dữ liệu quản trị. |
| **TC-20** | Tài khoản `User` thường truy cập trái phép vào `/Admin` | Security | 1. Đăng nhập bằng `user01` (`Role = User`).<br>2. Gõ trực tiếp URL `/Admin/Dashboard`, `/Admin/Places/Create`, `/Admin/Categories` hoặc gửi `POST /Admin/Places/Delete/1`. | Cookie của `user01` (`Role = User`) | Hệ thống từ chối truy cập với HTTP `403 Forbidden` và hiển thị trang `/Account/AccessDenied`. Không thể xem hoặc thay đổi bất kỳ dữ liệu quản trị nào. |
| **TC-21** | Gửi request POST thêm/xóa địa điểm không có Anti-Forgery Token (CSRF) | Security | 1. Đăng nhập `admin`, lấy Cookie phiên.<br>2. Dùng công cụ `curl`/Postman gửi `POST /Admin/Places/Delete/1` kèm Cookie nhưng **bỏ trường `__RequestVerificationToken`**. | POST request thiếu CSRF token | Hệ thống chặn request với HTTP `400 Bad Request`; bản ghi địa điểm `Id = 1` không bị xóa. |
| **TC-22** | Kiểm tra bảo vệ mật khẩu trong CSDL SQL Server | Security | 1. Mở SQL Server Management Studio / Azure Data Studio.<br>2. Chạy truy vấn `SELECT Username, PasswordHash, Role FROM dbo.Users`.<br>3. Tạo 2 tài khoản đặt cùng một mật khẩu để so sánh. | Bảng `dbo.Users` | Cột `PasswordHash` lưu chuỗi BCrypt (`$2a$12$...` hoặc `$2b$12$...`, dài 60 ký tự), không chứa plaintext; 2 tài khoản cùng mật khẩu có 2 chuỗi hash hoàn toàn khác nhau. |
| **TC-23** | Thử tấn công SQL Injection trên form Đăng nhập | Security | 1. Mở `/Account/Login`.<br>2. Nhập payload SQLi vào ô `Username` và bất kỳ chuỗi nào vào `Password`, nhấn **Đăng nhập**. | `Username`: `' OR '1'='1' --`<br>`Password`: `anything` | Đăng nhập thất bại, hiển thị thông báo sai tài khoản/mật khẩu, không cấp quyền Admin, không văng lỗi SQL. |
| **TC-24** | Chống Stored XSS ở mô tả/tên địa điểm | Security | 1. Đăng nhập `admin`, tạo địa điểm với `Summary` chứa `<script>alert('xss')</script>`.<br>2. Mở trang công khai `/Places` và `/Places/Details/{id}`. | `Summary`: `Địa điểm đẹp <script>alert('xss')</script>` | Trình duyệt hiển thị nguyên văn ký tự `<script>...` dưới dạng văn bản thuần (HTML-encoded), không thực thi hộp thoại `alert`. |
| **TC-26** | Chống Open Redirect sau đăng nhập & khóa tạm khi sai nhiều lần | Security | 1. Mở `/Account/Login?ReturnUrl=https://evil.com`, đăng nhập đúng `admin`.<br>2. Lặp lại với `ReturnUrl=//evil.com`.<br>3. Nhập sai mật khẩu `user01` 5 lần liên tiếp rồi nhập đúng. | `ReturnUrl` ngoài domain; 5 lần sai mật khẩu | (1)(2) Không chuyển hướng ra ngoài; về `/Admin/Dashboard` (Admin) hoặc `/`.<br>(3) Sau 5 lần sai, tài khoản bị khóa tạm 15 phút, thông báo chung, lần thử thứ 6 (kể cả đúng mật khẩu) bị từ chối; sự kiện được ghi log. |
| **TC-27** | Chống Overposting khi tạo địa điểm | Security | 1. Đăng nhập `admin`, mở `/Admin/Places/Create`.<br>2. Dùng DevTools/Postman thêm field lạ vào form POST (giữ CSRF token hợp lệ). | Field thêm: `Id=999`, `CreatedByUserId=2`, `ViewCount=10000`, `Role=Admin` | Địa điểm được tạo với `Id` do SQL Server sinh, `CreatedByUserId` = Id của admin đang đăng nhập, `ViewCount = 0`; các field lạ bị bỏ qua vì action chỉ bind `PlaceFormViewModel`. |

---

### Nhóm F: Quản trị bổ sung (Dashboard & sửa dữ liệu sai)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-25** | Admin xem Dashboard với số liệu đúng | Positive | 1. Chạy SQL `SELECT COUNT(*)` trên `Places`, `Categories`, `Users` để lấy số liệu tham chiếu.<br>2. Đăng nhập `admin`, mở `/Admin/Dashboard`. | Dữ liệu seed hiện có | Các thẻ thống kê (tổng địa điểm, số danh mục, số người dùng, số địa điểm nổi bật, tổng lượt xem) khớp số liệu SQL; danh sách 5 địa điểm cập nhật gần nhất đúng thứ tự `UpdatedAt/CreatedAt` giảm dần. |
| **TC-28** | Sửa địa điểm với dữ liệu sai không ghi đè CSDL | Negative | 1. Mở `/Admin/Places/Edit/{id}` của *Tháp Bà Ponagar*.<br>2. Xóa trống `Name`, nhập `Summary` > 300 ký tự, chọn `CategoryId` không tồn tại, nhấn **Cập nhật**.<br>3. Mở lại trang chi tiết công khai. | `Name = ""`, `Summary` 301+ ký tự, `CategoryId = 9999` | Form hiển thị lỗi validation tiếng Việt; bản ghi trong `Places` giữ nguyên giá trị cũ (không đổi `UpdatedAt`), ảnh cũ không bị xóa, trang công khai hiển thị dữ liệu cũ. |

---

### Nhóm G: Bài viết cộng đồng, Donate đẩy bài HOT & 4 Khu vực (`TC-29` .. `TC-38`)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-29** | Khách đăng bài viết giới thiệu khu vực hợp lệ (không cần đăng nhập) | Positive | 1. Mở trình duyệt ẩn danh (chưa đăng nhập), vào `/Articles/Create`.<br>2. Nhập tiêu đề, tóm tắt, nội dung, chọn khu vực `bac-nha-trang`, danh mục (tùy chọn), nhập `AuthorName` và `AuthorEmail`, nhấn **Gửi bài viết**.<br>3. Kiểm tra trang chủ `/`, trang `/Articles` và bảng `dbo.Articles` trong SQL Server. | `Title`: `"Khám phá Bắc Nha Trang 1 ngày"`, `Region`: `"bac-nha-trang"`, `AuthorName`: `"Nguyễn Văn An"` | Tạo bản ghi mới trong `Articles` với `Status = 'pending'`, `AuthorUserId = NULL`, `DonationTotal = 0`; hiển thị thông báo đã tiếp nhận chờ duyệt; bài viết **KHÔNG** hiển thị trên trang chủ hay `/Articles`. |
| **TC-30** | Khách đăng bài viết thiếu trường bắt buộc hoặc dữ liệu sai | Negative | 1. Mở `/Articles/Create`.<br>2. Lần lượt thử: để trống `Title`/`Content`/`AuthorName`; gửi `Region` không thuộc 4 khu vực; gửi `AuthorEmail = "khong-hop-le"`.<br>3. Nhấn **Gửi bài viết**. | Dữ liệu thiếu trường bắt buộc; `Region` sai; email sai định dạng | Hệ thống chặn lưu xuống CSDL, trả lại form kèm thông báo lỗi validation tiếng Việt rõ ràng ở từng trường, không phát sinh ngoại lệ SQL. |
| **TC-31** | Khách đăng bài viết chứa payload XSS trong nội dung | Security | 1. Mở `/Articles/Create`, gửi bài hợp lệ nhưng chèn `<script>alert('xss-article')</script>` vào `Content` và `AuthorName`.<br>2. Đăng nhập `admin`, mở `/Admin/Articles` xem bài chờ duyệt rồi duyệt bài.<br>3. Mở trang chi tiết công khai của bài viết vừa duyệt. | `Content`: `"Biển rất đẹp <script>alert('xss-article')</script>"` | Toàn bộ thẻ `<script>` bị Razor HTML-encode thành văn bản thuần ở cả màn hình duyệt của Admin lẫn trang công khai, không thực thi JavaScript (`alert` không xuất hiện). |
| **TC-32** | Chống spam đăng bài viết quá giới hạn | Security / Negative | 1. Từ cùng một địa chỉ IP, gửi liên tiếp ≥ 4 request `POST /Articles/Create` hợp lệ trong vòng 10 phút (vượt ngưỡng policy `"article-submit"` 3 bài/10 phút/IP).<br>2. Quan sát phản hồi ở lần gửi thứ 4. | 4 request `POST /Articles/Create` liên tiếp từ cùng IP | Request vượt ngưỡng bị chặn với HTTP `429 Too Many Requests`; không tạo thêm bản ghi trong `Articles`; sự kiện được ghi log `Warning`. |
| **TC-33** | Admin duyệt bài viết của khách | Positive | 1. Đăng nhập `admin`, mở `/Admin/Articles`.<br>2. Tìm bài viết đang `pending` tạo ở TC-29 và nhấn **Duyệt bài** (POST + CSRF token).<br>3. Mở trang công khai `/Articles` và trang chi tiết `/Articles/{slug}`. | `id` bài viết ở trạng thái `pending` | Bản ghi `Articles` cập nhật `Status = 'approved'`, `UpdatedAt` có giá trị; bài viết hiển thị công khai ngay trên `/Articles` và xem được chi tiết kèm tên tác giả. |
| **TC-34** | Admin từ chối bài viết của khách | Positive / Negative | 1. Tạo 1 bài viết khách mới ở trạng thái `pending`.<br>2. Đăng nhập `admin`, mở `/Admin/Articles`, nhấn **Từ chối**.<br>3. Kiểm tra trang công khai `/Articles` và truy cập trực tiếp `/Articles/{slug}`. | `id` bài viết ở trạng thái `pending` | Bản ghi `Articles` cập nhật `Status = 'rejected'`; bài viết vẫn ẩn hoàn toàn trên trang công khai và truy cập trực tiếp trả HTTP `404 Not Found`. |
| **TC-35** | Khách gửi yêu cầu ủng hộ (donate) bài viết mức `50.000đ` | Positive | 1. Mở trang chi tiết một bài viết đang công khai (`Articles.Status = 'approved'`).<br>2. Nhấn **Ủng hộ bài viết**, chọn mức `50.000đ` (15 ngày), nhập tên người ủng hộ và gửi.<br>3. Đăng nhập `admin`, mở `/Admin/Donations`. | `articleId` công khai, `Amount = 50000`, `DonorName = "Trần Minh"` | Hệ thống hiển thị trang hướng dẫn chuyển khoản mô phỏng kèm mã tham chiếu duy nhất; yêu cầu xuất hiện trong danh sách chờ xác nhận của Admin (`/Admin/Donations`, đọc từ `IMemoryCache`); `Articles.DonationTotal` và `BoostUntil` chưa đổi trước khi xác nhận. |
| **TC-36** | Admin xác nhận yêu cầu ủng hộ `50.000đ` cho bài viết | Positive | 1. Tại `/Admin/Donations`, nhấn **Xác nhận đã nhận tiền** cho yêu cầu `50.000đ` tạo ở TC-35.<br>2. Kiểm tra `DonationTotal` và `BoostUntil` trong `dbo.Articles`.<br>3. Tạo thêm 1 yêu cầu `30.000đ` (7 ngày) cho cùng bài viết đó và xác nhận tiếp để kiểm tra cộng dồn. | Yêu cầu chờ `50.000đ` (15 ngày), tiếp theo `30.000đ` (7 ngày) | Sau lần 1: `Articles.DonationTotal` tăng `50.000`, `BoostUntil = now + 15 ngày`, yêu cầu biến mất khỏi danh sách chờ. Sau lần 2: `DonationTotal` tăng thêm `30.000` (tổng `+80.000`), `BoostUntil` cộng nối tiếp thêm 7 ngày (`max(now, BoostUntil) + 7 ngày`). |
| **TC-37** | Thứ tự ưu tiên bài viết đang boost (**HOT**) và khi hết hạn boost | Positive | 1. Sau TC-36, mở trang chủ `/` và trang `/Articles`.<br>2. Kiểm tra vị trí bài viết vừa được boost và nhãn hiển thị.<br>3. Cập nhật `Articles.BoostUntil` về thời điểm quá khứ (`DATEADD(DAY, -1, SYSUTCDATETIME())`) rồi tải lại trang. | Bài viết có `BoostUntil > now` so với `BoostUntil < now` | Khi `BoostUntil > now`: bài viết hiển thị ở đầu danh sách và có badge **HOT**. Khi hết hạn (`BoostUntil <= now`): badge **HOT** biến mất và bài viết tự quay về vị trí sắp xếp thông thường. |
| **TC-38** | Lọc danh sách theo 4 khu vực và fallback khi khu vực không hợp lệ | Positive / Negative | 1. Lần lượt truy cập `/Places?region=nha-trang`, `bac-nha-trang`, `nam-nha-trang`, `tay-nha-trang` (và tương tự trên `/Articles?region=...`).<br>2. Truy cập `/Places?region=khong-ton-tai`. | 4 khóa khu vực hợp lệ và 1 chuỗi không hợp lệ (`khong-ton-tai`) | (1) Mỗi khu vực trả về chính xác các bản ghi công khai có `Region` tương ứng và hiển thị đúng nhãn tiếng Việt.<br>(2) Với `region=khong-ton-tai`: không phát sinh lỗi 400/500, hệ thống tự fallback hiển thị tất cả khu vực. |

---

### Nhóm H: Đánh giá địa điểm (`TC-39` .. `TC-46`)

| ID | Mô tả Test Case | Loại | Các bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi |
|---|---|---|---|---|---|
| **TC-39** | Gửi đánh giá khi chưa đăng nhập | Security / Negative | 1. Mở trình duyệt ẩn danh (chưa đăng nhập).<br>2. Gửi `POST /Reviews/Submit` (hoặc nhấn nút gửi đánh giá trên trang chi tiết địa điểm). | Không có Cookie đăng nhập | Bị chặn bởi `[Authorize]`, trả HTTP `302` chuyển hướng sang `/Account/Login?ReturnUrl=...`; không tạo bản ghi trong `dbo.Reviews`. |
| **TC-40** | Người dùng đã đăng nhập gửi đánh giá hợp lệ | Positive | 1. Đăng nhập bằng `user01`.<br>2. Mở `/Places/Details/{id}`, chọn `Rating = 5`, nhập `Comment = "Cảnh đẹp, nước trong xanh"` và nhấn **Gửi đánh giá**. | `PlaceId` công khai, `Rating = 5`, `Comment` hợp lệ | Lưu thành công vào `dbo.Reviews` với `UserId = user01.Id`; đánh giá **hiển thị ngay** trên trang chi tiết địa điểm mà không cần Admin duyệt. |
| **TC-41** | Gửi đánh giá không hợp lệ (`Rating` ngoài 1..5, `Comment` > 1000 ký tự, `PlaceId` không tồn tại hoặc chưa xuất bản) | Negative | 1. Đăng nhập `user01`.<br>2. Lần lượt gửi `POST /Reviews/Submit` với: (a) `Rating = 0` và `Rating = 6`; (b) `Comment` dài 1001 ký tự; (c) `PlaceId = 999999` (không tồn tại); (d) `PlaceId` của một địa điểm có `IsPublished = 0`. | `Rating = 0/6`; `Comment` 1001 ký tự; `PlaceId = 999999`; `PlaceId = <draftPlaceId>` | (a)(b) Hệ thống từ chối lưu xuống CSDL, trả lỗi validation tiếng Việt cho `Rating`/`Comment`, không phát sinh ngoại lệ SQL `CK_Reviews_Rating`.<br>(c)(d) Trả về HTTP `404 Not Found` (không cho phép đánh giá địa điểm không tồn tại hoặc chưa xuất bản). |
| **TC-42** | Mỗi người dùng chỉ có 1 đánh giá / địa điểm (gửi lần 2 = cập nhật) | Positive | 1. Đăng nhập `user01` (đã đánh giá địa điểm ở TC-40).<br>2. Gửi lại đánh giá cho cùng `PlaceId` với `Rating = 4`, `Comment = "Cập nhật nhận xét lần 2"`.<br>3. Kiểm tra bảng `dbo.Reviews`. | Cùng `(PlaceId, user01.Id)`, `Rating = 4` | Không tạo bản ghi thứ 2 (tuân thủ `UQ_Reviews_Place_User`); bản ghi cũ được cập nhật `Rating = 4`, `Comment` mới và `UpdatedAt` có giá trị. |
| **TC-43** | Sửa / xóa đánh giá của mình OK; sửa / xóa đánh giá người khác bị chặn | Security | 1. Đăng nhập `user01`, sửa và xóa đánh giá của chính mình → kiểm tra.<br>2. Tạo đánh giá bằng `admin` trên cùng địa điểm.<br>3. Đăng nhập lại `user01`, thử gửi `POST /Reviews/Delete/{adminReviewId}` (hoặc cố sửa review của `admin`). | `reviewId` của chính mình vs `reviewId` của người khác | (1) Sửa/xóa đánh giá của chính mình thành công.<br>(2) Sửa/xóa đánh giá của người khác bị từ chối với HTTP `403 Forbidden` hoặc `404 Not Found`; dữ liệu của `admin` không bị thay đổi. |
| **TC-44** | Chống XSS trong nội dung nhận xét đánh giá | Security | 1. Đăng nhập `user01`, gửi đánh giá với `Comment = "<script>alert('xss-review')</script>"`.<br>2. Tải lại `/Places/Details/{id}` bằng trình duyệt thường và ẩn danh. | `Comment`: `<script>alert('xss-review')</script>` | Chuỗi `<script>...` được Razor HTML-encode thành văn bản thuần, không thực thi hộp thoại `alert`. |
| **TC-45** | Tính đúng điểm đánh giá trung bình (`AVG(Rating)`) | Positive | 1. Đảm bảo một địa điểm có 2 đánh giá: `user01` chấm `5` sao và `admin` chấm `4` sao.<br>2. Mở `/Places/Details/{id}`.<br>3. `user01` sửa thành `3` sao rồi tải lại trang. | 2 đánh giá: `(5, 4)` rồi đổi thành `(3, 4)` | Ban đầu hiển thị điểm trung bình `4.5` (2 đánh giá); sau khi sửa hiển thị `3.5` (2 đánh giá); danh sách sắp xếp mới nhất trước. |
| **TC-46** | Rate limit khi spam gửi/cập nhật đánh giá | Security / Negative | 1. Đăng nhập `user01`.<br>2. Gửi liên tiếp ≥ 11 request `POST /Reviews/Submit` trong vòng 10 phút (vượt ngưỡng `10 lần / 10 phút / user + IP`). | 11 request `POST /Reviews/Submit` liên tiếp | Request thứ 11 bị chặn với HTTP `429 Too Many Requests` và ghi log `Warning`. |

---

## 3. Mẫu nhật ký thực thi & theo dõi sửa lỗi (dùng ở Tuần 7 – CLO3)

Trong Tuần 7, sinh viên cập nhật bảng kết quả thực thi thực tế và lưu bằng chứng các lỗi đã khắc phục:

### 3.1. Bảng tổng hợp kết quả chạy Test

| Nhóm Test Case | Phạm vi | Số lượng |
|---|---|---|
| Nhóm A (`TC-01..TC-05`) | Đăng nhập, Đăng ký & Đăng xuất | 5 |
| Nhóm B (`TC-06..TC-09`) | Trang chủ, danh sách, chi tiết công khai | 4 |
| Nhóm C (`TC-10..TC-12`) | Tìm kiếm & bảo mật ô tìm kiếm | 3 |
| Nhóm D (`TC-13..TC-18`) | Quản trị CRUD Places & Categories | 6 |
| Nhóm E (`TC-19..TC-24`, `TC-26`, `TC-27`) | Phân quyền & Bảo mật nâng cao | 8 |
| Nhóm F (`TC-25`, `TC-28`) | Quản trị bổ sung (Dashboard & Edit validation) | 2 |
| Nhóm G (`TC-29..TC-38`) | Bài viết cộng đồng, Donate đẩy bài HOT & 4 Khu vực | 10 |
| Nhóm H (`TC-39..TC-46`) | Đánh giá địa điểm (đăng nhập, hiện ngay, 1/user, XSS, AVG, rate limit) | 8 |
| **Tổng cộng** | **Toàn bộ hệ thống (`TC-01`..`TC-46`)** | **46** |

| ID | Trạng thái Lần 1 | Mã Bug Issue (nếu Fail) | Trạng thái sau sửa (Lần 2) | Ghi chú / Minh chứng |
|---|---|---|---|---|
| TC-01..TC-28 | *(Chờ chạy Tuần 7)* | — | — | — |
| TC-29..TC-38 | *(Chờ chạy sau khi hoàn tất bài viết & donate)* | — | — | — |
| TC-39..TC-46 | *(Chờ chạy sau khi hoàn tất tính năng đánh giá)* | — | — | — |

### 3.2. Tiêu chí nghiệm thu kiểm thử (Exit Criteria)
- 100% Test Case thuộc nhóm **Security (`TC-12`, `TC-15`, `TC-19`..`TC-24`, `TC-26`, `TC-27`, `TC-31`, `TC-32`, `TC-39`, `TC-43`, `TC-44`, `TC-46`)** phải đạt **Pass** (không cho phép tồn tại lỗi bảo mật, phân quyền, IDOR, XSS hay spam).
- 100% Test Case chức năng chính và mở rộng (**46/46** Test Case: `TC-01`..`TC-46`) đạt **Pass**.
- `dotnet test` chạy xanh toàn bộ không lỗi biên dịch và không test bị skip.
- Toàn bộ Issue lỗi phát hiện ở Lần 1 đều có PR sửa lỗi được sinh viên review theo checklist tại [docs/07-quy-trinh-lam-viec-va-review.md](07-quy-trinh-lam-viec-va-review.md) và đóng Issue kèm tham chiếu commit.
