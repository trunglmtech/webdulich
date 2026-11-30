# 02. Thiết Kế Cơ Sở Dữ Liệu (SQL Server)

Tài liệu đặc tả cấu trúc cơ sở dữ liệu quan hệ trên **Microsoft SQL Server** theo mô hình **5 bảng** (**3 bảng lõi** theo CLO2: `Users`, `Categories`, `Places` + **2 bảng mở rộng có chủ đích**: `Articles`, `Reviews`), kèm kiểu dữ liệu, khóa chính/khóa ngoại, ràng buộc toàn vẹn, chỉ mục (indexes), sơ đồ ERD bằng Mermaid, kế hoạch migration và dữ liệu khởi tạo (seed data).

> **Tổng số bảng CSDL**: **5 bảng** = **3 bảng lõi** (`Users`, `Categories`, `Places`) + **2 bảng mở rộng** (`Articles`, `Reviews`).

---

## 1. Quy ước thiết kế CSDL & Vì sao 5 bảng

### 1.1. Vì sao 5 bảng (3 bảng lõi + 2 bảng mở rộng)
Ở phiên bản thiết kế cũ, để giữ cứng đúng 3 bảng, hệ thống từng gộp bài khách gửi và điểm đánh giá vào bảng `Places`. Cách làm đó phát sinh hai sai lệch nghiệp vụ nghiêm trọng:
1. **Khách không tạo địa điểm**: Bài khách gửi thực chất là **bài viết giới thiệu khu vực** (cần Admin duyệt, có thể được donate để đẩy lên đầu), khác hoàn toàn với **địa điểm du lịch chính thức** (`Places`) do Admin quản lý.
2. **Đánh giá không phải là bài viết**: Đánh giá là **nhận xét + chấm điểm 1–5 sao gắn lên một địa điểm** bởi người dùng đã đăng nhập, hiển thị ngay không qua duyệt, và mỗi người chỉ đánh giá 1 lần cho mỗi địa điểm.

Do đó, dự án chốt mô hình **3 bảng lõi + 2 bảng mở rộng**:
- **3 bảng lõi (`Users`, `Categories`, `Places`)**: Giữ nguyên đúng thiết kế chuẩn theo **CLO2**, đảm bảo mọi nghiệp vụ cốt lõi (tài khoản, danh mục, địa điểm chính thức) sạch và chuẩn hóa.
- **2 bảng mở rộng (`Articles`, `Reviews`)**: Tách bạch hai thực thể độc lập về vòng đời, quyền thao tác và ràng buộc toàn vẹn — tránh trộn khái niệm, loại bỏ hoàn toàn các cột `NULL` dư thừa và triệt tiêu mâu thuẫn trạng thái giữa `IsPublished` và `ApprovalStatus` trên `Places`.

### 1.2. Quy ước kỹ thuật
- **Hệ quản trị CSDL**: Microsoft SQL Server (2019/2022 Express hoặc LocalDB).
- **Tên CSDL dự kiến**: `NhaTrangTravelDb`.
- **Chuẩn Unicode tiếng Việt**: Toàn bộ cột lưu chuỗi tiếng Việt dùng kiểu `NVARCHAR(...)`. Các cột mã/khóa phân loại (`Region`, `Status`, `Role`) dùng `NVARCHAR` lưu khóa ASCII cố định để so khớp ổn định và ánh xạ nhãn tiếng Việt ở tầng ứng dụng.
- **Thời gian**: Lưu theo UTC với kiểu `DATETIME2` (`DEFAULT SYSUTCDATETIME()`) và chuyển đổi sang múi giờ Việt Nam (`UTC+7`) khi hiển thị.
- **Khóa chính**: `INT IDENTITY(1,1)`.
- **Quy ước đặt tên ràng buộc & chỉ mục**: `PK_<Table>`, `FK_<Table>_<RefTable>`, `UQ_<Table>_<Col>`, `CK_<Table>_<Col>`, `DF_<Table>_<Col>`, `IX_<Table>_<Col>`.
- **Quy tắc hiển thị công khai**:
  - Địa điểm công khai: `Places.IsPublished = 1`.
  - Bài viết công khai: `Articles.Status = N'approved'` (không dùng cột `IsPublished` riêng để tránh mâu thuẫn trạng thái).
  - Đánh giá công khai: mọi bản ghi `Reviews` của địa điểm đó, sắp xếp `CreatedAt DESC`; điểm trung bình = `AVG(CAST(Rating AS FLOAT))`.

---

## 2. Sơ đồ thực thể liên kết (ERD – Mermaid)

```mermaid
erDiagram
    USERS {
        int Id PK "IDENTITY(1,1), NOT NULL"
        nvarchar(50) Username UK "NOT NULL, UQ_Users_Username"
        nvarchar(100) Email UK "NOT NULL, UQ_Users_Email"
        nvarchar(255) PasswordHash "NOT NULL, BCrypt 12"
        nvarchar(100) FullName "NOT NULL"
        nvarchar(20) Role "NOT NULL, DEFAULT User, CHECK Admin or User"
        bit IsActive "NOT NULL, DEFAULT 1"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    CATEGORIES {
        int Id PK "IDENTITY(1,1), NOT NULL"
        nvarchar(100) Name UK "NOT NULL, UQ_Categories_Name"
        nvarchar(120) Slug UK "NOT NULL, UQ_Categories_Slug"
        nvarchar(500) Description "NULL"
        int DisplayOrder "NOT NULL, DEFAULT 0"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    PLACES {
        int Id PK "IDENTITY(1,1), NOT NULL"
        nvarchar(150) Name "NOT NULL"
        nvarchar(180) Slug UK "NOT NULL, UQ_Places_Slug"
        nvarchar(300) Summary "NOT NULL"
        nvarchar(max) Description "NOT NULL"
        nvarchar(255) Address "NOT NULL"
        nvarchar(500) ImageUrl "NULL"
        nvarchar(100) OpeningHours "NULL"
        nvarchar(100) TicketPrice "NULL"
        nvarchar(20) Region "NOT NULL, DEFAULT nha-trang, CHECK 4 khu vuc"
        bit IsFeatured "NOT NULL, DEFAULT 0"
        bit IsPublished "NOT NULL, DEFAULT 1"
        int ViewCount "NOT NULL, DEFAULT 0, CHECK >= 0"
        int CategoryId FK "NOT NULL, FK_Places_Categories, NO ACTION"
        int CreatedByUserId FK "NOT NULL, FK_Places_Users, NO ACTION"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    ARTICLES {
        int Id PK "IDENTITY(1,1), NOT NULL"
        nvarchar(200) Title "NOT NULL"
        nvarchar(220) Slug UK "NOT NULL, UQ_Articles_Slug"
        nvarchar(500) Summary "NULL"
        nvarchar(max) Content "NOT NULL"
        nvarchar(500) ImageUrl "NULL"
        nvarchar(20) Region "NOT NULL, CHECK 4 khu vuc"
        int CategoryId FK "NULL, FK_Articles_Categories, NO ACTION"
        int AuthorUserId FK "NULL, FK_Articles_Users, NO ACTION"
        nvarchar(100) AuthorName "NOT NULL"
        nvarchar(100) AuthorEmail "NULL"
        nvarchar(20) Status "NOT NULL, DEFAULT pending, CHECK pending approved rejected"
        bit IsFeatured "NOT NULL, DEFAULT 0"
        decimal DonationTotal "DECIMAL(18,0), NOT NULL, DEFAULT 0, CHECK >= 0"
        datetime2 BoostUntil "NULL"
        int ViewCount "NOT NULL, DEFAULT 0, CHECK >= 0"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    REVIEWS {
        int Id PK "IDENTITY(1,1), NOT NULL"
        int PlaceId FK "NOT NULL, FK_Reviews_Places, CASCADE"
        int UserId FK "NOT NULL, FK_Reviews_Users, NO ACTION"
        int Rating "NOT NULL, CHECK 1..5"
        nvarchar(1000) Comment "NULL"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    CATEGORIES ||--o{ PLACES : "phan loai 1-N"
    USERS ||--o{ PLACES : "quan ly 1-N"
    CATEGORIES |o--o{ ARTICLES : "phan loai tuy chon 0..1-N"
    USERS |o--o{ ARTICLES : "tac gia dang nhap 0..1-N"
    PLACES ||--o{ REVIEWS : "co danh gia 1-N"
    USERS ||--o{ REVIEWS : "viet danh gia 1-N"
```

---

## 3. Đặc tả chi tiết 5 bảng

### 3.1. Bảng lõi 1: `Users` (Người dùng & Quản trị viên)

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của người dùng |
| `Username` | `NVARCHAR(50)` | `NOT NULL`, `UNIQUE` (`UQ_Users_Username`) | Tên đăng nhập |
| `Email` | `NVARCHAR(100)` | `NOT NULL`, `UNIQUE` (`UQ_Users_Email`) | Địa chỉ email duy nhất |
| `PasswordHash` | `NVARCHAR(255)` | `NOT NULL` | Chuỗi mật khẩu đã hash bằng BCrypt (work factor 12) |
| `FullName` | `NVARCHAR(100)` | `NOT NULL` | Họ tên hiển thị tiếng Việt |
| `Role` | `NVARCHAR(20)` | `NOT NULL`, `DF_Users_Role` (`DEFAULT N'User'`), `CK_Users_Role` (`CHECK (Role IN (N'Admin', N'User'))`) | Vai trò phân quyền |
| `IsActive` | `BIT` | `NOT NULL`, `DF_Users_IsActive` (`DEFAULT 1`) | Trạng thái hoạt động (`1`: hoạt động, `0`: bị khóa) |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DF_Users_CreatedAt` (`DEFAULT SYSUTCDATETIME()`) | Thời điểm tạo tài khoản (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm cập nhật gần nhất (UTC) |

---

### 3.2. Bảng lõi 2: `Categories` (Loại địa điểm du lịch)

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của danh mục |
| `Name` | `NVARCHAR(100)` | `NOT NULL`, `UNIQUE` (`UQ_Categories_Name`) | Tên loại địa điểm (tiếng Việt) |
| `Slug` | `NVARCHAR(120)` | `NOT NULL`, `UNIQUE` (`UQ_Categories_Slug`) | Chuỗi không dấu dùng cho URL lọc/SEO |
| `Description` | `NVARCHAR(500)` | `NULL` | Mô tả ngắn về loại địa điểm |
| `DisplayOrder` | `INT` | `NOT NULL`, `DF_Categories_DisplayOrder` (`DEFAULT 0`) | Thứ tự hiển thị trên menu/bộ lọc |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DF_Categories_CreatedAt` (`DEFAULT SYSUTCDATETIME()`) | Thời điểm tạo (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm cập nhật gần nhất (UTC) |

---

### 3.3. Bảng lõi 3: `Places` (Địa điểm du lịch chính thức do Admin quản lý)

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của địa điểm |
| `Name` | `NVARCHAR(150)` | `NOT NULL` | Tên địa điểm (vd: *Tháp Bà Ponagar*, *Vịnh Ninh Vân*) |
| `Slug` | `NVARCHAR(180)` | `NOT NULL`, `UNIQUE` (`UQ_Places_Slug`) | Đường dẫn thân thiện duy nhất |
| `Summary` | `NVARCHAR(300)` | `NOT NULL` | Mô tả tóm tắt hiển thị trên thẻ danh sách |
| `Description` | `NVARCHAR(MAX)` | `NOT NULL` | Mô tả chi tiết địa điểm |
| `Address` | `NVARCHAR(255)` | `NOT NULL` | Địa chỉ cụ thể tại Nha Trang, Khánh Hòa |
| `ImageUrl` | `NVARCHAR(500)` | `NULL` | Đường dẫn tương đối tới ảnh đại diện |
| `OpeningHours` | `NVARCHAR(100)` | `NULL` | Giờ mở cửa tham khảo |
| `TicketPrice` | `NVARCHAR(100)` | `NULL` | Giá vé tham khảo |
| `Region` | `NVARCHAR(20)` | `NOT NULL`, `DF_Places_Region` (`DEFAULT N'nha-trang'`), `CK_Places_Region` (`CHECK IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')`) | Khu vực (4 khu vực của Nha Trang) |
| `IsFeatured` | `BIT` | `NOT NULL`, `DF_Places_IsFeatured` (`DEFAULT 0`) | Đánh dấu địa điểm nổi bật trên Trang chủ |
| `IsPublished` | `BIT` | `NOT NULL`, `DF_Places_IsPublished` (`DEFAULT 1`) | Trạng thái xuất bản (`1`: công khai, `0`: ẩn/nháp) |
| `ViewCount` | `INT` | `NOT NULL`, `DF_Places_ViewCount` (`DEFAULT 0`), `CK_Places_ViewCount` (`CHECK (ViewCount >= 0)`) | Số lượt xem chi tiết |
| `CategoryId` | `INT` | `NOT NULL`, `FK_Places_Categories` (`ON DELETE NO ACTION`) | Khóa ngoại xác định loại địa điểm |
| `CreatedByUserId` | `INT` | `NOT NULL`, `FK_Places_Users` (`ON DELETE NO ACTION`) | Khóa ngoại xác định Admin tạo địa điểm |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DF_Places_CreatedAt` (`DEFAULT SYSUTCDATETIME()`) | Thời điểm tạo bản ghi (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm chỉnh sửa gần nhất (UTC) |

> **Xử lý các cột mở rộng cũ (legacy) trên `Places`**:
> 7 cột từng được thêm ở mô hình 3 bảng cũ (`OwnerType`, `ApprovalStatus`, `AuthorName`, `AuthorEmail`, `Rating`, `DonationTotal`, `BoostUntil`) **sẽ ngừng sử dụng** sau khi nghiệp vụ chuyển sang `Articles` và `Reviews`.
> - **Kế hoạch dọn theo 2 giai đoạn (Expand/Contract)**:
>   1. **Giai đoạn 1 (Migration thêm `Articles` & `Reviews`)**: Giữ nguyên 7 cột này trên `Places` (đánh dấu legacy, ngừng đọc/ghi ở service mới) để không gây mất dữ liệu đột ngột và giữ tương thích trong lúc tái cấu trúc mã nguồn PR #12/#13/#14.
>   2. **Giai đoạn 2 (Migration dọn dẹp sau khi hoàn tất tái cấu trúc)**: Drop 7 cột legacy cùng các constraint/index cũ (`CK_Places_OwnerType`, `CK_Places_ApprovalStatus`, `CK_Places_Rating`, `CK_Places_DonationTotal`, `CK_Places_PublishedRequiresApproved`, `CK_Places_AdminAlwaysApproved`, `IX_Places_ApprovalStatus`, `IX_Places_BoostUntil`, `IX_Places_Public`). Cột `Region` **tiếp tục được giữ và sử dụng chính thức**.

---

### 3.4. Bảng mở rộng 1: `Articles` (Bài viết giới thiệu khu vực)

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của bài viết |
| `Title` | `NVARCHAR(200)` | `NOT NULL` | Tiêu đề bài viết |
| `Slug` | `NVARCHAR(220)` | `NOT NULL`, `UNIQUE` (`UQ_Articles_Slug`) | Đường dẫn thân thiện duy nhất |
| `Summary` | `NVARCHAR(500)` | `NULL` | Tóm tắt ngắn của bài viết (tùy chọn) |
| `Content` | `NVARCHAR(MAX)` | `NOT NULL` | Nội dung chi tiết bài viết |
| `ImageUrl` | `NVARCHAR(500)` | `NULL` | Đường dẫn ảnh minh họa (tùy chọn) |
| `Region` | `NVARCHAR(20)` | `NOT NULL`, `CK_Articles_Region` (`CHECK IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')`) | Khu vực bài viết giới thiệu |
| `CategoryId` | `INT` | `NULL`, `FK_Articles_Categories` (`ON DELETE NO ACTION`) | Danh mục liên quan (tùy chọn) |
| `AuthorUserId` | `INT` | `NULL`, `FK_Articles_Users` (`ON DELETE NO ACTION`) | Tài khoản tác giả (`NULL` khi khách vãng lai chưa đăng nhập) |
| `AuthorName` | `NVARCHAR(100)` | `NOT NULL` | Tên tác giả hiển thị |
| `AuthorEmail` | `NVARCHAR(100)` | `NULL` | Email liên hệ của tác giả (tùy chọn) |
| `Status` | `NVARCHAR(20)` | `NOT NULL`, `DF_Articles_Status` (`DEFAULT N'pending'`), `CK_Articles_Status` (`CHECK IN (N'pending', N'approved', N'rejected')`) | Trạng thái kiểm duyệt — nguồn chân lý duy nhất cho hiển thị công khai |
| `IsFeatured` | `BIT` | `NOT NULL`, `DF_Articles_IsFeatured` (`DEFAULT 0`) | Đánh dấu bài viết nổi bật |
| `DonationTotal` | `DECIMAL(18,0)` | `NOT NULL`, `DF_Articles_DonationTotal` (`DEFAULT 0`), `CK_Articles_DonationTotal` (`CHECK (DonationTotal >= 0)`) | Tổng tiền ủng hộ đã được Admin xác nhận (VNĐ) |
| `BoostUntil` | `DATETIME2` | `NULL` | Mốc thời gian (UTC) đẩy bài viết lên trang đầu (`BoostUntil > SYSUTCDATETIME()` ⇒ bài **HOT**) |
| `ViewCount` | `INT` | `NOT NULL`, `DF_Articles_ViewCount` (`DEFAULT 0`), `CK_Articles_ViewCount` (`CHECK (ViewCount >= 0)`) | Số lượt xem bài viết |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DF_Articles_CreatedAt` (`DEFAULT SYSUTCDATETIME()`) | Thời điểm tạo bài viết (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm cập nhật gần nhất (UTC) |

#### Bất biến bảng `Articles`
| Mã | Quy tắc bất biến |
|---|---|
| **ART-INV-1** | Bài viết mới do khách tạo **LUÔN** có `Status = 'pending'`. |
| **ART-INV-2** | Chỉ bài viết có `Status = 'approved'` mới được coi là công khai. Bảng `Articles` **không có cột `IsPublished` riêng** — trạng thái duyệt (`Status`) là nguồn chân lý duy nhất, giúp loại bỏ hoàn toàn mâu thuẫn hai cờ (`IsPublished` vs `ApprovalStatus`) như ở mô hình cũ. |
| **ART-INV-3** | `BoostUntil` và `DonationTotal` chỉ được thay đổi bởi luồng xác nhận donate của `Admin`. |

#### Bảng mức ủng hộ (donate) mô phỏng cho `Articles`
| Mức tiền (VNĐ) | Số ngày đẩy lên đầu (`BoostUntil`) | Công thức cập nhật khi Admin xác nhận |
|---|---|---|
| `30.000đ` | `7 ngày` | `DonationTotal += 30000`; `BoostUntil = max(now, BoostUntil) + 7 ngày` |
| `50.000đ` | `15 ngày` | `DonationTotal += 50000`; `BoostUntil = max(now, BoostUntil) + 15 ngày` |
| `100.000đ` | `30 ngày` | `DonationTotal += 100000`; `BoostUntil = max(now, BoostUntil) + 30 ngày` |
| `200.000đ` | `60 ngày` | `DonationTotal += 200000`; `BoostUntil = max(now, BoostUntil) + 60 ngày` |

---

### 3.5. Bảng mở rộng 2: `Reviews` (Đánh giá một địa điểm)

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của đánh giá |
| `PlaceId` | `INT` | `NOT NULL`, `FK_Reviews_Places` (`ON DELETE CASCADE`) | Khóa ngoại trỏ tới địa điểm được đánh giá |
| `UserId` | `INT` | `NOT NULL`, `FK_Reviews_Users` (`ON DELETE NO ACTION`) | Khóa ngoại trỏ tới người dùng đã đăng nhập gửi đánh giá |
| `Rating` | `INT` | `NOT NULL`, `CK_Reviews_Rating` (`CHECK (Rating BETWEEN 1 AND 5)`) | Điểm đánh giá từ 1 đến 5 sao |
| `Comment` | `NVARCHAR(1000)` | `NULL` | Nội dung nhận xét (tùy chọn) |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DF_Reviews_CreatedAt` (`DEFAULT SYSUTCDATETIME()`) | Thời điểm gửi đánh giá (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm sửa đánh giá gần nhất (UTC) |

- **Ràng buộc duy nhất**: `UQ_Reviews_Place_User` trên `(PlaceId, UserId)` — mỗi người dùng chỉ có tối đa 1 đánh giá cho mỗi địa điểm.
- **Lựa chọn hành vi xóa cho `Reviews.PlaceId`**: Chọn **`ON DELETE CASCADE`** (`DeleteBehavior.Cascade` trong EF Core).
  - *Lý do*: Đánh giá là thực thể phụ thuộc hoàn toàn vào địa điểm và không có ý nghĩa độc lập khi địa điểm đã bị xóa. Khi Admin chủ động xóa một địa điểm (đã qua bước xác nhận `UC-12`), việc tự động xóa các đánh giá đi kèm tránh làm kẹt thao tác quản trị và không để lại dữ liệu mồ côi. Riêng `Reviews.UserId` giữ `ON DELETE NO ACTION` vì hệ thống khóa tài khoản bằng `Users.IsActive = 0` thay vì xóa cứng.

#### Bất biến bảng `Reviews`
| Mã | Quy tắc bất biến |
|---|---|
| **REV-INV-1** | Chỉ người **đã đăng nhập** mới gửi được đánh giá (`UserId NOT NULL`). |
| **REV-INV-2** | Đánh giá **hiển thị ngay**, **KHÔNG** qua quy trình duyệt. |
| **REV-INV-3** | Muốn sửa đánh giá thì cập nhật `Rating`/`Comment` và `UpdatedAt` của bản ghi cũ (do ràng buộc `UQ_Reviews_Place_User`), không tạo bản ghi mới. |

---

## 4. Mối quan hệ, Chỉ mục & Đánh đổi thiết kế

### 4.1. Phân tích quan hệ
1. **`Categories (1) — (N) Places`**: Bắt buộc (`CategoryId NOT NULL`, `ON DELETE NO ACTION`).
2. **`Users (1) — (N) Places`**: Bắt buộc (`CreatedByUserId NOT NULL`, `ON DELETE NO ACTION`).
3. **`Categories (0..1) — (N) Articles`**: Tùy chọn (`CategoryId NULL`, `ON DELETE NO ACTION`).
4. **`Users (0..1) — (N) Articles`**: Tùy chọn (`AuthorUserId NULL` khi khách vãng lai đăng bài, `ON DELETE NO ACTION`).
5. **`Places (1) — (N) Reviews`**: Bắt buộc (`PlaceId NOT NULL`, `ON DELETE CASCADE`).
6. **`Users (1) — (N) Reviews`**: Bắt buộc (`UserId NOT NULL`, `ON DELETE NO ACTION`).

### 4.2. Danh sách Index tối ưu truy vấn

| Tên Index | Bảng | Cột | Mục đích |
|---|---|---|---|
| `UQ_Users_Username` | `Users` | `Username` (Unique) | Tra cứu đăng nhập & chống trùng username |
| `UQ_Users_Email` | `Users` | `Email` (Unique) | Chống trùng email khi đăng ký |
| `UQ_Categories_Name` | `Categories` | `Name` (Unique) | Chống trùng tên danh mục |
| `UQ_Categories_Slug` | `Categories` | `Slug` (Unique) | Tra cứu lọc theo slug |
| `UQ_Places_Slug` | `Places` | `Slug` (Unique) | Truy cập URL chi tiết địa điểm |
| `IX_Places_CategoryId` | `Places` | `CategoryId` | Lọc địa điểm theo danh mục & join |
| `IX_Places_CreatedByUserId` | `Places` | `CreatedByUserId` | Join thông tin quản trị viên tạo |
| `IX_Places_Published_Featured` | `Places` | `IsPublished`, `IsFeatured`, `CreatedAt DESC` | Truy vấn Trang chủ & danh sách địa điểm công khai |
| `IX_Places_Name` | `Places` | `Name` | Sắp xếp và tìm kiếm theo tên địa điểm |
| `IX_Places_Region` | `Places` | `Region` | Lọc địa điểm theo 4 khu vực |
| `UQ_Articles_Slug` | `Articles` | `Slug` (Unique) | Truy cập URL chi tiết bài viết |
| `IX_Articles_Status` | `Articles` | `Status` | Lọc bài viết công khai (`approved`) và hàng đợi chờ duyệt (`pending`) |
| `IX_Articles_Region` | `Articles` | `Region` | Lọc bài viết theo 4 khu vực |
| `IX_Articles_BoostUntil` | `Articles` | `BoostUntil DESC` *(Filtered: `WHERE BoostUntil IS NOT NULL`)* | Truy vấn bài viết đang boost (**HOT**) |
| `IX_Articles_CategoryId` | `Articles` | `CategoryId` | Lọc bài viết theo danh mục |
| `IX_Articles_AuthorUserId` | `Articles` | `AuthorUserId` | Tra cứu bài viết theo tác giả đã đăng nhập |
| `UQ_Reviews_Place_User` | `Reviews` | `PlaceId`, `UserId` (Unique) | Đảm bảo mỗi user chỉ đánh giá 1 lần / địa điểm; đồng thời phục vụ tra cứu và tính `AVG(Rating)` theo `PlaceId` (không cần `IX_Reviews_PlaceId` riêng) |
| `IX_Reviews_UserId` | `Reviews` | `UserId` | Tra cứu đánh giá theo người dùng |

### 4.3. Đánh đổi thiết kế cho hàng đợi Donate (`IMemoryCache`)
Danh sách yêu cầu ủng hộ bài viết chờ Admin xác nhận vẫn lưu tạm trong `IMemoryCache` (TTL 24 giờ, không tạo bảng lịch sử giao dịch riêng):
1. Mất danh sách chờ nếu ứng dụng khởi động lại; chỉ các khoản đã xác nhận mới lưu bền vững vào `Articles.DonationTotal` và `Articles.BoostUntil`.
2. Không hỗ trợ chạy nhiều instance (scale-out) khi dùng bộ nhớ cục bộ.
3. Không lưu lịch sử giao dịch chi tiết và không tích hợp cổng thanh toán thật / hoàn tiền tự động.

---

## 5. Script SQL DDL đầy đủ (đối chiếu với EF Core Migration)

```sql
-- 1. Bảng lõi: Users
CREATE TABLE dbo.Users (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Username      NVARCHAR(50)      NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
    Email         NVARCHAR(100)     NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordHash  NVARCHAR(255)     NOT NULL,
    FullName      NVARCHAR(100)     NOT NULL,
    Role          NVARCHAR(20)      NOT NULL CONSTRAINT DF_Users_Role DEFAULT N'User'
                                             CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'User')),
    IsActive      BIT               NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
    CreatedAt     DATETIME2         NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt     DATETIME2         NULL
);

-- 2. Bảng lõi: Categories
CREATE TABLE dbo.Categories (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    Name          NVARCHAR(100)     NOT NULL CONSTRAINT UQ_Categories_Name UNIQUE,
    Slug          NVARCHAR(120)     NOT NULL CONSTRAINT UQ_Categories_Slug UNIQUE,
    Description   NVARCHAR(500)     NULL,
    DisplayOrder  INT               NOT NULL CONSTRAINT DF_Categories_DisplayOrder DEFAULT 0,
    CreatedAt     DATETIME2         NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt     DATETIME2         NULL
);

-- 3. Bảng lõi: Places
CREATE TABLE dbo.Places (
    Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Places PRIMARY KEY,
    Name             NVARCHAR(150)     NOT NULL,
    Slug             NVARCHAR(180)     NOT NULL CONSTRAINT UQ_Places_Slug UNIQUE,
    Summary          NVARCHAR(300)     NOT NULL,
    Description      NVARCHAR(MAX)     NOT NULL,
    Address          NVARCHAR(255)     NOT NULL,
    ImageUrl         NVARCHAR(500)     NULL,
    OpeningHours     NVARCHAR(100)     NULL,
    TicketPrice      NVARCHAR(100)     NULL,
    Region           NVARCHAR(20)      NOT NULL CONSTRAINT DF_Places_Region DEFAULT N'nha-trang'
                                                CONSTRAINT CK_Places_Region CHECK (Region IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')),
    IsFeatured       BIT               NOT NULL CONSTRAINT DF_Places_IsFeatured DEFAULT 0,
    IsPublished      BIT               NOT NULL CONSTRAINT DF_Places_IsPublished DEFAULT 1,
    ViewCount        INT               NOT NULL CONSTRAINT DF_Places_ViewCount DEFAULT 0
                                                CONSTRAINT CK_Places_ViewCount CHECK (ViewCount >= 0),
    CategoryId       INT               NOT NULL,
    CreatedByUserId  INT               NOT NULL,
    CreatedAt        DATETIME2         NOT NULL CONSTRAINT DF_Places_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt        DATETIME2         NULL,

    CONSTRAINT FK_Places_Categories FOREIGN KEY (CategoryId)
        REFERENCES dbo.Categories(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Places_Users FOREIGN KEY (CreatedByUserId)
        REFERENCES dbo.Users(Id) ON DELETE NO ACTION
);

CREATE INDEX IX_Places_CategoryId ON dbo.Places(CategoryId);
CREATE INDEX IX_Places_CreatedByUserId ON dbo.Places(CreatedByUserId);
CREATE INDEX IX_Places_Published_Featured ON dbo.Places(IsPublished, IsFeatured, CreatedAt DESC);
CREATE INDEX IX_Places_Name ON dbo.Places(Name);
CREATE INDEX IX_Places_Region ON dbo.Places(Region);

-- 4. Bảng mở rộng 1: Articles (Bài viết giới thiệu khu vực)
CREATE TABLE dbo.Articles (
    Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Articles PRIMARY KEY,
    Title          NVARCHAR(200)     NOT NULL,
    Slug           NVARCHAR(220)     NOT NULL CONSTRAINT UQ_Articles_Slug UNIQUE,
    Summary        NVARCHAR(500)     NULL,
    Content        NVARCHAR(MAX)     NOT NULL,
    ImageUrl       NVARCHAR(500)     NULL,
    Region         NVARCHAR(20)      NOT NULL CONSTRAINT CK_Articles_Region
                                              CHECK (Region IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')),
    CategoryId     INT               NULL,
    AuthorUserId   INT               NULL,
    AuthorName     NVARCHAR(100)     NOT NULL,
    AuthorEmail    NVARCHAR(100)     NULL,
    Status         NVARCHAR(20)      NOT NULL CONSTRAINT DF_Articles_Status DEFAULT N'pending'
                                              CONSTRAINT CK_Articles_Status CHECK (Status IN (N'pending', N'approved', N'rejected')),
    IsFeatured     BIT               NOT NULL CONSTRAINT DF_Articles_IsFeatured DEFAULT 0,
    DonationTotal  DECIMAL(18,0)     NOT NULL CONSTRAINT DF_Articles_DonationTotal DEFAULT 0
                                              CONSTRAINT CK_Articles_DonationTotal CHECK (DonationTotal >= 0),
    BoostUntil     DATETIME2         NULL,
    ViewCount      INT               NOT NULL CONSTRAINT DF_Articles_ViewCount DEFAULT 0
                                              CONSTRAINT CK_Articles_ViewCount CHECK (ViewCount >= 0),
    CreatedAt      DATETIME2         NOT NULL CONSTRAINT DF_Articles_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt      DATETIME2         NULL,

    CONSTRAINT FK_Articles_Categories FOREIGN KEY (CategoryId)
        REFERENCES dbo.Categories(Id) ON DELETE NO ACTION,
    CONSTRAINT FK_Articles_Users FOREIGN KEY (AuthorUserId)
        REFERENCES dbo.Users(Id) ON DELETE NO ACTION
);

CREATE INDEX IX_Articles_Status ON dbo.Articles(Status);
CREATE INDEX IX_Articles_Region ON dbo.Articles(Region);
CREATE INDEX IX_Articles_BoostUntil ON dbo.Articles(BoostUntil DESC)
    WHERE BoostUntil IS NOT NULL;
CREATE INDEX IX_Articles_CategoryId ON dbo.Articles(CategoryId);
CREATE INDEX IX_Articles_AuthorUserId ON dbo.Articles(AuthorUserId);

-- 5. Bảng mở rộng 2: Reviews (Đánh giá một địa điểm)
CREATE TABLE dbo.Reviews (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Reviews PRIMARY KEY,
    PlaceId    INT               NOT NULL,
    UserId     INT               NOT NULL,
    Rating     INT               NOT NULL CONSTRAINT CK_Reviews_Rating CHECK (Rating BETWEEN 1 AND 5),
    Comment    NVARCHAR(1000)    NULL,
    CreatedAt  DATETIME2         NOT NULL CONSTRAINT DF_Reviews_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt  DATETIME2         NULL,

    CONSTRAINT FK_Reviews_Places FOREIGN KEY (PlaceId)
        REFERENCES dbo.Places(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Reviews_Users FOREIGN KEY (UserId)
        REFERENCES dbo.Users(Id) ON DELETE NO ACTION,
    CONSTRAINT UQ_Reviews_Place_User UNIQUE (PlaceId, UserId)
);

-- UQ_Reviews_Place_User (PlaceId, UserId) đã tạo unique index với cột dẫn đầu PlaceId nên không cần IX_Reviews_PlaceId riêng.
CREATE INDEX IX_Reviews_UserId ON dbo.Reviews(UserId);
```

### 5.1. Kế hoạch Migration nâng cấp từ CSDL hiện có
1. **Tạo 2 bảng mới (`AddArticlesAndReviews`)**: Sinh EF Core Migration tạo `dbo.Articles` và `dbo.Reviews` cùng toàn bộ khóa ngoại, `CHECK`, `DEFAULT`, `UNIQUE` và chỉ mục như DDL trên.
2. **Backfill dữ liệu**: **Không cần backfill** — dữ liệu seed hiện tại gồm 14 địa điểm chính thức trong `Places` vẫn giữ nguyên vai trò địa điểm; `Articles` và `Reviews` khởi tạo rỗng (có thể bổ sung dữ liệu mẫu riêng trong `DbSeeder` nếu cần demo).
3. **Ảnh hưởng tới dữ liệu hiện có**: Không làm mất hay thay đổi 14 bản ghi địa điểm và 5 danh mục đang có trong `Places`/`Categories`. 7 cột legacy trên `Places` (`OwnerType`, `ApprovalStatus`, `AuthorName`, `AuthorEmail`, `Rating`, `DonationTotal`, `BoostUntil`) được giữ lại tạm thời trong giai đoạn chuyển đổi và sẽ được drop bằng một migration dọn dẹp riêng sau khi hoàn tất tái cấu trúc các PR liên quan.

---

## 6. Dữ liệu khởi tạo mẫu (Seed Data)

1. **Tài khoản mẫu (`Users`)** — mật khẩu mẫu được hash bằng BCrypt (work factor 12):
   - `admin` (`admin@nhatrang.local`, `Role = Admin`, `IsActive = 1`).
   - `user01` (`user01@nhatrang.local`, `Role = User`, `IsActive = 1`) — dùng kiểm thử phân quyền và gửi đánh giá địa điểm.
   - `lockeduser` (`lockeduser@nhatrang.local`, `Role = User`, `IsActive = 0`).
2. **Danh mục mẫu (`Categories` – 5 loại)**:
   - *Biển & Đảo*, *Văn hóa & Lịch sử*, *Khu vui chơi & Giải trí*, *Sinh thái & Khám phá*, *Ẩm thực & Chợ đêm*.
3. **Địa điểm mẫu (`Places` – 14 địa điểm phân bổ đủ 4 khu vực)**:
   - `nha-trang` (6): Vịnh Nha Trang, Nhà thờ Núi Nha Trang, Chùa Long Sơn, Chợ Đầm, Chợ Xóm Mới, Công viên nước Hòn Tằm.
   - `bac-nha-trang` (2): Tháp Bà Ponagar, Hòn Chồng.
   - `nam-nha-trang` (5): Hòn Mun, VinWonders Nha Trang, Bãi Dài Cam Ranh, Đảo Bình Ba, Làng chài Nha Trang.
   - `tay-nha-trang` (1): Thác Yang Bay.
