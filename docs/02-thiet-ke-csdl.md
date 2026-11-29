# 02. Thiết Kế Cơ Sở Dữ Liệu (SQL Server)

Tài liệu đặc tả cấu trúc cơ sở dữ liệu quan hệ trên **Microsoft SQL Server** gồm đúng **3 bảng chuẩn theo CLO2**: `Users`, `Categories`, `Places`, kèm kiểu dữ liệu, khóa chính/khóa ngoại, ràng buộc toàn vẹn, chỉ mục (indexes), sơ đồ ERD bằng Mermaid, phần mở rộng **8 cột mới trên `Places`** (không tạo thêm bảng) cho 3 chức năng mở rộng (khách gửi review, donate đẩy bài lên đầu, phân 4 khu vực) và dữ liệu khởi tạo (seed data).

> **Tổng số bảng CSDL**: **3 bảng** (`Users`, `Categories`, `Places`). Tuyệt đối không tạo thêm bảng mới (`Posts`, `Donations`, `Regions`).

---

## 1. Quy ước thiết kế CSDL

- **Hệ quản trị CSDL**: Microsoft SQL Server (2019/2022 Express hoặc LocalDB).
- **Tên CSDL dự kiến**: `NhaTrangTravelDb`.
- **Số bảng cố định**: Giữ đúng **3 bảng** (`Users`, `Categories`, `Places`) xuyên suốt đồ án.
- **Chuẩn Unicode tiếng Việt**: Toàn bộ cột lưu chuỗi tiếng Việt dùng kiểu `NVARCHAR(...)` (tuyệt đối không dùng `VARCHAR` cho dữ liệu hiển thị tiếng Việt). Các cột mã/khóa phân loại (`Region`, `OwnerType`, `ApprovalStatus`) dùng `NVARCHAR` lưu khóa ASCII cố định để so khớp ổn định và ánh xạ nhãn tiếng Việt ở tầng ứng dụng.
- **Thời gian**: Lưu theo UTC với kiểu `DATETIME2` (`DEFAULT SYSUTCDATETIME()`) và chuyển đổi sang múi giờ Việt Nam (`UTC+7`) khi hiển thị.
- **Khóa chính**: `INT IDENTITY(1,1)` giúp đơn giản, dễ truy vấn và tối ưu index cho phạm vi đồ án.
- **Toàn vẹn tham chiếu**: Sử dụng `ON DELETE NO ACTION` (`DeleteBehavior.Restrict` trong EF Core) giữa `Categories → Places` và `Users → Places` để ngăn xóa nhầm dữ liệu cha đang được tham chiếu.
- **Quy ước hiển thị bài review khách**: Bài do khách gửi luôn khởi tạo `IsPublished = 0` (`false`) và `ApprovalStatus = 'pending'`. Khi Admin duyệt mới đặt `IsPublished = 1` (`true`) và `ApprovalStatus = 'approved'`; khi từ chối đặt `IsPublished = 0` và `ApprovalStatus = 'rejected'`. Nhờ vậy mọi truy vấn công khai cũ lọc `IsPublished = 1` tự động ẩn bài chưa duyệt mà không phải sửa query cũ.

---

## 2. Sơ đồ thực thể liên kết (ERD – Mermaid)

```mermaid
erDiagram
    USERS {
        int Id PK "IDENTITY(1,1), NOT NULL"
        nvarchar(50) Username UK "NOT NULL, UQ_Users_Username"
        nvarchar(100) Email UK "NOT NULL, UQ_Users_Email"
        nvarchar(255) PasswordHash "NOT NULL, BCrypt"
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
        bit IsFeatured "NOT NULL, DEFAULT 0"
        bit IsPublished "NOT NULL, DEFAULT 1"
        int ViewCount "NOT NULL, DEFAULT 0, CHECK ViewCount >= 0"
        nvarchar(20) Region "NOT NULL, DEFAULT nha-trang, CHECK 4 khu vuc"
        nvarchar(10) OwnerType "NOT NULL, DEFAULT admin, CHECK admin or tourist"
        nvarchar(20) ApprovalStatus "NOT NULL, DEFAULT approved, CHECK pending approved rejected"
        nvarchar(100) AuthorName "NULL"
        nvarchar(100) AuthorEmail "NULL"
        int Rating "NULL, CHECK 1..5"
        decimal DonationTotal "DECIMAL(18,0), NOT NULL, DEFAULT 0, CHECK >= 0"
        datetime2 BoostUntil "NULL"
        int CategoryId FK "NOT NULL, FK_Places_Categories, ON DELETE NO ACTION"
        int CreatedByUserId FK "NOT NULL, FK_Places_Users, ON DELETE NO ACTION"
        datetime2 CreatedAt "NOT NULL, DEFAULT SYSUTCDATETIME"
        datetime2 UpdatedAt "NULL"
    }

    CATEGORIES ||--o{ PLACES : "phan loai 1-N"
    USERS ||--o{ PLACES : "tao va quan ly 1-N"
```

> **Đối chiếu đồng bộ (review N3)**: Mọi cột trong ERD ở trên khớp 1–1 với bảng đặc tả mục 3 và script SQL mục 5 về tên, kiểu, `NOT NULL`, `UNIQUE`, `DEFAULT`, `CHECK`, `FK` và `ON DELETE NO ACTION`. Khi sửa schema phải sửa đồng thời cả 3 nơi và EF Core Fluent API.

---

## 3. Đặc tả chi tiết 3 bảng

### 3.1. Bảng `Users` (Người dùng & Quản trị viên)

Lưu trữ thông tin tài khoản đăng nhập và phân quyền (`Admin` / `User`).

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của người dùng |
| `Username` | `NVARCHAR(50)` | `NOT NULL`, `UNIQUE` (`UQ_Users_Username`) | Tên đăng nhập (không trùng lặp, không chứa khoảng trắng) |
| `Email` | `NVARCHAR(100)` | `NOT NULL`, `UNIQUE` (`UQ_Users_Email`) | Địa chỉ email duy nhất |
| `PasswordHash` | `NVARCHAR(255)` | `NOT NULL` | Chuỗi mật khẩu đã hash bằng BCrypt (work factor 12) |
| `FullName` | `NVARCHAR(100)` | `NOT NULL` | Họ tên hiển thị tiếng Việt |
| `Role` | `NVARCHAR(20)` | `NOT NULL`, `DEFAULT N'User'`, `CHECK (Role IN (N'Admin', N'User'))` | Vai trò phân quyền |
| `IsActive` | `BIT` | `NOT NULL`, `DEFAULT 1` | Trạng thái hoạt động (`1`: hoạt động, `0`: bị khóa) |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Thời điểm tạo tài khoản (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm cập nhật gần nhất (UTC) |

---

### 3.2. Bảng `Categories` (Loại địa điểm du lịch)

Phân loại các nhóm địa điểm tại Nha Trang (ví dụ: *Biển & Đảo*, *Văn hóa & Lịch sử*, *Khu vui chơi*, *Ẩm thực*, *Sinh thái & Nghỉ dưỡng*).

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của danh mục |
| `Name` | `NVARCHAR(100)` | `NOT NULL`, `UNIQUE` (`UQ_Categories_Name`) | Tên loại địa điểm (tiếng Việt) |
| `Slug` | `NVARCHAR(120)` | `NOT NULL`, `UNIQUE` (`UQ_Categories_Slug`) | Chuỗi không dấu dùng cho URL lọc/SEO (vd: `bien-va-dao`) |
| `Description` | `NVARCHAR(500)` | `NULL` | Mô tả ngắn về loại địa điểm |
| `DisplayOrder` | `INT` | `NOT NULL`, `DEFAULT 0` | Thứ tự hiển thị trên menu/bộ lọc |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Thời điểm tạo (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm cập nhật gần nhất (UTC) |

---

### 3.3. Bảng `Places` (Địa điểm du lịch & Bài review khách)

Lưu toàn bộ nội dung địa điểm du lịch chính thức do `Admin` quản lý và bài review do khách gửi (phân biệt bằng `OwnerType` và kiểm duyệt qua `ApprovalStatus`), kèm phân loại 4 khu vực và trạng thái ủng hộ đẩy bài (**HOT**). Tổng số bảng toàn CSDL vẫn giữ đúng **3 bảng**.

| Tên cột | Kiểu dữ liệu SQL Server | Ràng buộc (Constraints) | Mô tả |
|---|---|---|---|
| `Id` | `INT` | `PRIMARY KEY IDENTITY(1,1)` | Mã định danh duy nhất của địa điểm / bài review |
| `Name` | `NVARCHAR(150)` | `NOT NULL` | Tên địa điểm hoặc tiêu đề bài review (vd: *Tháp Bà Ponagar*, *Vịnh Ninh Vân*) |
| `Slug` | `NVARCHAR(180)` | `NOT NULL`, `UNIQUE` (`UQ_Places_Slug`) | Đường dẫn thân thiện duy nhất (vd: `thap-ba-ponagar`) |
| `Summary` | `NVARCHAR(300)` | `NOT NULL` | Mô tả tóm tắt hiển thị trên thẻ danh sách |
| `Description` | `NVARCHAR(MAX)` | `NOT NULL` | Mô tả chi tiết địa điểm hoặc nội dung bài review |
| `Address` | `NVARCHAR(255)` | `NOT NULL` | Địa chỉ cụ thể tại Nha Trang, Khánh Hòa |
| `ImageUrl` | `NVARCHAR(500)` | `NULL` | Đường dẫn tương đối tới ảnh đại diện (vd: `/uploads/places/abc.jpg`) |
| `OpeningHours` | `NVARCHAR(100)` | `NULL` | Giờ mở cửa tham khảo (vd: `06:00 - 18:00 hàng ngày`) |
| `TicketPrice` | `NVARCHAR(100)` | `NULL` | Giá vé tham khảo (vd: `30.000 VNĐ/người` hoặc `Miễn phí`) |
| `IsFeatured` | `BIT` | `NOT NULL`, `DEFAULT 0` | Đánh dấu địa điểm nổi bật hiển thị trên Trang chủ |
| `IsPublished` | `BIT` | `NOT NULL`, `DEFAULT 1` | Trạng thái xuất bản (`1`: công khai, `0`: bản nháp/chờ duyệt/ẩn). Bài khách gửi luôn tạo với `0` và chỉ chuyển `1` khi Admin duyệt |
| `ViewCount` | `INT` | `NOT NULL`, `DEFAULT 0`, `CHECK (ViewCount >= 0)` | Số lượt xem chi tiết |
| `Region` | `NVARCHAR(20)` | `NOT NULL`, `DF_Places_Region` (`DEFAULT N'nha-trang'`), `CK_Places_Region` (`CHECK IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')`) | Khu vực (lưu khóa ASCII; UI hiển thị nhãn tiếng Việt: *Nha Trang*, *Bắc Nha Trang*, *Nam Nha Trang*, *Tây Nha Trang*) |
| `OwnerType` | `NVARCHAR(10)` | `NOT NULL`, `DF_Places_OwnerType` (`DEFAULT N'admin'`), `CK_Places_OwnerType` (`CHECK IN (N'admin', N'tourist')`) | Phân biệt địa điểm chính thức (`admin`) với bài review khách gửi (`tourist`) |
| `ApprovalStatus` | `NVARCHAR(20)` | `NOT NULL`, `DF_Places_ApprovalStatus` (`DEFAULT N'approved'`), `CK_Places_ApprovalStatus` (`CHECK IN (N'pending', N'approved', N'rejected')`) | Trạng thái duyệt; bài khách tạo với `'pending'`, duyệt → `'approved'`, từ chối → `'rejected'` |
| `AuthorName` | `NVARCHAR(100)` | `NULL` | Tên khách du lịch gửi bài review |
| `AuthorEmail` | `NVARCHAR(100)` | `NULL` | Email khách du lịch gửi bài (tùy chọn) |
| `Rating` | `INT` | `NULL`, `CK_Places_Rating` (`CHECK (Rating BETWEEN 1 AND 5)`) | Điểm đánh giá review từ 1 đến 5 sao (`NULL` với địa điểm chính thức của Admin nếu không đánh giá) |
| `DonationTotal` | `DECIMAL(18,0)` | `NOT NULL`, `DF_Places_DonationTotal` (`DEFAULT 0`), `CK_Places_DonationTotal` (`CHECK (DonationTotal >= 0)`) | Tổng số tiền ủng hộ đã được Admin xác nhận (đơn vị VNĐ) |
| `BoostUntil` | `DATETIME2` | `NULL` | Mốc thời gian (UTC) đẩy bài lên đầu trang chủ/danh sách (`BoostUntil > SYSUTCDATETIME()` ⇒ bài **HOT**) |
| `CategoryId` | `INT` | `NOT NULL`, `FK → Categories(Id)` (`ON DELETE NO ACTION`) | Khóa ngoại xác định loại địa điểm |
| `CreatedByUserId` | `INT` | `NOT NULL`, `FK → Users(Id)` (`ON DELETE NO ACTION`) | Khóa ngoại xác định Admin tạo địa điểm (với bài khách `OwnerType = 'tourist'`, gán tới tài khoản quản trị mặc định để giữ toàn vẹn khóa ngoại, trong khi tên tác giả hiển thị từ `AuthorName`) |
| `CreatedAt` | `DATETIME2` | `NOT NULL`, `DEFAULT SYSUTCDATETIME()` | Thời điểm tạo bản ghi (UTC) |
| `UpdatedAt` | `DATETIME2` | `NULL` | Thời điểm chỉnh sửa gần nhất (UTC) |

#### Bảng mức ủng hộ (donate) mô phỏng
| Mức tiền (VNĐ) | Số ngày đẩy lên đầu (`BoostUntil`) | Công thức cập nhật khi Admin xác nhận |
|---|---|---|
| `30.000đ` | `7 ngày` | `DonationTotal += 30000`; `BoostUntil = max(now, BoostUntil) + 7 ngày` |
| `50.000đ` | `15 ngày` | `DonationTotal += 50000`; `BoostUntil = max(now, BoostUntil) + 15 ngày` |
| `100.000đ` | `30 ngày` | `DonationTotal += 100000`; `BoostUntil = max(now, BoostUntil) + 30 ngày` |
| `200.000đ` | `60 ngày` | `DonationTotal += 200000`; `BoostUntil = max(now, BoostUntil) + 60 ngày` |

---

## 4. Mối quan hệ, Chỉ mục & Đánh đổi thiết kế

### 4.1. Phân tích quan hệ
1. **`Categories (1) — (N) Places`**:
   - Mỗi loại địa điểm có thể chứa 0 hoặc nhiều địa điểm.
   - Mỗi địa điểm bắt buộc thuộc đúng 1 loại địa điểm (`CategoryId NOT NULL`).
   - Ràng buộc `ON DELETE NO ACTION`: Không cho xóa danh mục nếu vẫn còn địa điểm liên kết; giao diện Admin phải hiển thị thông báo rõ ràng thay vì để văng ngoại lệ SQL.
2. **`Users (1) — (N) Places`**:
   - Mỗi quản trị viên có thể tạo nhiều địa điểm du lịch.
   - Mỗi địa điểm ghi nhận người tạo (`CreatedByUserId NOT NULL`) để truy vết trách nhiệm nội dung (với bài khách gửi, trỏ về tài khoản quản trị mặc định và phân biệt bằng `OwnerType = 'tourist'`, `AuthorName`).

### 4.2. Danh sách Index tối ưu truy vấn

| Tên Index | Bảng | Cột | Mục đích |
|---|---|---|---|
| `UQ_Users_Username` | `Users` | `Username` (Unique) | Tăng tốc tra cứu đăng nhập & chống trùng username |
| `UQ_Users_Email` | `Users` | `Email` (Unique) | Chống trùng email khi đăng ký |
| `UQ_Categories_Name` | `Categories` | `Name` (Unique) | Chống trùng tên danh mục |
| `UQ_Categories_Slug` | `Categories` | `Slug` (Unique) | Tra cứu lọc theo slug |
| `UQ_Places_Slug` | `Places` | `Slug` (Unique) | Truy cập URL chi tiết thân thiện |
| `IX_Places_CategoryId` | `Places` | `CategoryId` | Tối ưu lọc địa điểm theo danh mục & join |
| `IX_Places_CreatedByUserId` | `Places` | `CreatedByUserId` | Tối ưu join thông tin tác giả |
| `IX_Places_Published_Featured` | `Places` | `IsPublished`, `IsFeatured`, `CreatedAt DESC` | Tối ưu truy vấn Trang chủ & danh sách công khai |
| `IX_Places_Name` | `Places` | `Name` | Hỗ trợ sắp xếp và tìm kiếm theo tên địa điểm |
| `IX_Places_Region` | `Places` | `Region` | Tối ưu lọc địa điểm theo 4 khu vực |
| `IX_Places_ApprovalStatus` | `Places` | `ApprovalStatus` | Tối ưu truy vấn hàng đợi bài review chờ duyệt của Admin |
| `IX_Places_BoostUntil` | `Places` | `BoostUntil` | Tối ưu truy vấn và sắp xếp ưu tiên các bài đang được đẩy (**HOT**) |

### 4.3. Đánh đổi thiết kế (Design Trade-offs) khi giữ đúng 3 bảng
Để tuân thủ tuyệt đối ràng buộc **đúng 3 bảng** (`Users`, `Categories`, `Places`) theo yêu cầu đồ án (CLO2) mà vẫn đáp ứng 3 chức năng mở rộng, thiết kế chấp nhận các đánh đổi có chủ đích sau:
1. **Không có bảng lịch sử giao dịch donate (`Donations`)**: CSDL chỉ lưu tổng số tiền đã xác nhận (`DonationTotal`) và mốc hết hạn đẩy bài (`BoostUntil`) trực tiếp trên `Places`. Hệ thống **không lưu lịch sử chi tiết từng lần ủng hộ** (tên từng nhà hảo tâm, thời điểm từng giao dịch). Điều này đủ cho bài toán hiển thị tổng ủng hộ và xếp hạng HOT ở phạm vi đồ án.
2. **Hàng đợi xác nhận ủng hộ nằm trong `IMemoryCache` (mất khi restart)**: Các yêu cầu donate đang chờ Admin đối chiếu chuyển khoản được lưu trong bộ nhớ đệm `IMemoryCache` (TTL 24 giờ). Khi ứng dụng khởi động lại (restart/recycle), danh sách chờ chưa xác nhận sẽ bị xóa trống; dữ liệu các khoản đã được Admin xác nhận thì đã lưu bền vững trên `Places.DonationTotal` và `Places.BoostUntil` trong SQL Server.
3. **Không có bảng khu vực (`Regions`) riêng**: 4 khu vực cố định của Nha Trang được ràng buộc bằng `CK_Places_Region` kết hợp enum `RegionType` trong code. Nếu tương lai cần thêm/sửa khu vực động từ giao diện quản trị sẽ cần tách bảng riêng.
4. **Dùng chung bảng `Places` cho địa điểm chính thức và bài review khách**: Một số cột chỉ có giá trị ở bài review khách (`AuthorName`, `AuthorEmail`, `Rating`) sẽ mang giá trị `NULL` ở bài chính thức của Admin; bù lại tận dụng toàn bộ luồng xem danh sách, chi tiết, tìm kiếm, phân trang và quy ước `IsPublished = 0` ẩn bài chờ duyệt mà không làm phình schema.

---

## 5. Script SQL tham khảo (đối chiếu với EF Core Migration)

> Trong quá trình cài đặt (Tuần 1), schema này sẽ được sinh tự động thông qua **Entity Framework Core Code-First Migrations** để đồng bộ chặt chẽ giữa C# Models và SQL Server. Script dưới đây dùng để minh họa và kiểm tra lại cấu trúc khi phản biện (CLO2 & CLO4).

```sql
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

CREATE TABLE dbo.Categories (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    Name          NVARCHAR(100)     NOT NULL CONSTRAINT UQ_Categories_Name UNIQUE,
    Slug          NVARCHAR(120)     NOT NULL CONSTRAINT UQ_Categories_Slug UNIQUE,
    Description   NVARCHAR(500)     NULL,
    DisplayOrder  INT               NOT NULL CONSTRAINT DF_Categories_DisplayOrder DEFAULT 0,
    CreatedAt     DATETIME2         NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt     DATETIME2         NULL
);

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
    IsFeatured       BIT               NOT NULL CONSTRAINT DF_Places_IsFeatured DEFAULT 0,
    IsPublished      BIT               NOT NULL CONSTRAINT DF_Places_IsPublished DEFAULT 1,
    ViewCount        INT               NOT NULL CONSTRAINT DF_Places_ViewCount DEFAULT 0
                                                CONSTRAINT CK_Places_ViewCount CHECK (ViewCount >= 0),
    Region           NVARCHAR(20)      NOT NULL CONSTRAINT DF_Places_Region DEFAULT N'nha-trang'
                                                CONSTRAINT CK_Places_Region CHECK (Region IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')),
    OwnerType        NVARCHAR(10)      NOT NULL CONSTRAINT DF_Places_OwnerType DEFAULT N'admin'
                                                CONSTRAINT CK_Places_OwnerType CHECK (OwnerType IN (N'admin', N'tourist')),
    ApprovalStatus   NVARCHAR(20)      NOT NULL CONSTRAINT DF_Places_ApprovalStatus DEFAULT N'approved'
                                                CONSTRAINT CK_Places_ApprovalStatus CHECK (ApprovalStatus IN (N'pending', N'approved', N'rejected')),
    AuthorName       NVARCHAR(100)     NULL,
    AuthorEmail      NVARCHAR(100)     NULL,
    Rating           INT               NULL     CONSTRAINT CK_Places_Rating CHECK (Rating BETWEEN 1 AND 5),
    DonationTotal    DECIMAL(18,0)     NOT NULL CONSTRAINT DF_Places_DonationTotal DEFAULT 0
                                                CONSTRAINT CK_Places_DonationTotal CHECK (DonationTotal >= 0),
    BoostUntil       DATETIME2         NULL,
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
CREATE INDEX IX_Places_ApprovalStatus ON dbo.Places(ApprovalStatus);
CREATE INDEX IX_Places_BoostUntil ON dbo.Places(BoostUntil);
```

### 5.1. Script DDL nâng cấp (ALTER TABLE) cho CSDL hiện có

Khi nâng cấp từ schema 3 bảng ban đầu bằng EF Core Migration, 8 cột mới cùng các ràng buộc và chỉ mục được bổ sung trực tiếp trên `dbo.Places`:

```sql
ALTER TABLE dbo.Places ADD
    Region         NVARCHAR(20)  NOT NULL CONSTRAINT DF_Places_Region DEFAULT N'nha-trang',
    OwnerType      NVARCHAR(10)  NOT NULL CONSTRAINT DF_Places_OwnerType DEFAULT N'admin',
    ApprovalStatus NVARCHAR(20)  NOT NULL CONSTRAINT DF_Places_ApprovalStatus DEFAULT N'approved',
    AuthorName     NVARCHAR(100) NULL,
    AuthorEmail    NVARCHAR(100) NULL,
    Rating         INT           NULL,
    DonationTotal  DECIMAL(18,0) NOT NULL CONSTRAINT DF_Places_DonationTotal DEFAULT 0,
    BoostUntil     DATETIME2     NULL;

ALTER TABLE dbo.Places ADD
    CONSTRAINT CK_Places_Region CHECK (Region IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')),
    CONSTRAINT CK_Places_OwnerType CHECK (OwnerType IN (N'admin', N'tourist')),
    CONSTRAINT CK_Places_ApprovalStatus CHECK (ApprovalStatus IN (N'pending', N'approved', N'rejected')),
    CONSTRAINT CK_Places_Rating CHECK (Rating BETWEEN 1 AND 5),
    CONSTRAINT CK_Places_DonationTotal CHECK (DonationTotal >= 0);

CREATE INDEX IX_Places_Region ON dbo.Places(Region);
CREATE INDEX IX_Places_ApprovalStatus ON dbo.Places(ApprovalStatus);
CREATE INDEX IX_Places_BoostUntil ON dbo.Places(BoostUntil);
```

---

## 6. Dữ liệu khởi tạo mẫu (Seed Data dự kiến)

Để website có thể chạy và trình diễn ngay sau khi chạy `dotnet ef database update`:

1. **Tài khoản mẫu (`Users`)** — mật khẩu mẫu được hash bằng BCrypt khi seed (chỉ dùng cho môi trường phát triển/demo đồ án):
   - `admin` (`admin@nhatrangtravel.local`, `Role = Admin`) — tài khoản quản trị mặc định.
   - `user01` (`user01@nhatrangtravel.local`, `Role = User`) — tài khoản người dùng thường phục vụ test phân quyền (TC-02, TC-20).
2. **Danh mục mẫu (`Categories` – 5 loại)**:
   - *Biển & Đảo* (`bien-va-dao`)
   - *Văn hóa & Lịch sử* (`van-hoa-va-lich-su`)
   - *Khu vui chơi & Giải trí* (`khu-vui-choi-giai-tri`)
   - *Sinh thái & Khám phá* (`sinh-thai-kham-pha`)
   - *Ẩm thực & Chợ đêm* (`am-thuc-cho-dem`)
3. **Địa điểm mẫu (`Places` – tối thiểu 12–15 địa điểm đặc trưng Nha Trang)**:
   - Tháp Bà Ponagar, Đảo Hòn Mun, Vịnh Ninh Vân, VinWonders Nha Trang, Chùa Long Sơn, Viện Hải dương học, Bãi Dài, Hòn Chồng, Đảo Điệp Sơn, Nhà thờ Núi (Nhà thờ Đá), Chợ Đầm, Suối khoáng nóng I-Resort.
