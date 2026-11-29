# Website Giới Thiệu Du Lịch Nha Trang (ASP.NET MVC)

Đồ án môn học cá nhân xây dựng **Website giới thiệu địa điểm du lịch Nha Trang và hệ thống quản trị nội dung** theo mô hình **ASP.NET MVC** kết hợp **SQL Server**, đáp ứng đầy đủ 4 chuẩn đầu ra (CLO1 – CLO4) trong kế hoạch thực hiện **8 tuần**.

---

## 1. Mục tiêu đồ án & Chuẩn đầu ra (CLO)

- **CLO1 – Phân tích & phạm vi sản phẩm**: Xây dựng website giới thiệu địa điểm du lịch Nha Trang kèm trang quản trị nội dung.
  - *Đầu vào*: Thông tin địa điểm (tên, mô tả, hình ảnh, loại địa điểm, địa chỉ), từ khóa tìm kiếm, tài khoản đăng nhập.
  - *Đầu ra*: Trang chủ, trang danh sách địa điểm, trang chi tiết, kết quả tìm kiếm/lọc, trang quản trị CRUD.
  - *Ràng buộc*: Chỉ `Admin` được thêm/sửa/xóa; kiểm tra hợp lệ dữ liệu đầu vào; mật khẩu được mã hóa an toàn (hash); giao diện responsive sử dụng tốt trên điện thoại.
- **CLO2 – Thiết kế hệ thống**: Thiết kế chuẩn mô hình **MVC (Model – View – Controller)**, CSDL **3 bảng (`Users`, `Categories`, `Places`)** trên SQL Server, đầy đủ sơ đồ Use Case, ERD và thiết kế giao diện các trang chính.
- **CLO3 – Cài đặt & kiểm thử**: Cài đặt hoàn chỉnh website chạy ổn định trên máy cục bộ, xây dựng bảng test case (positive, negative, security), sửa lỗi sau kiểm thử và cung cấp hướng dẫn cài đặt – sử dụng.
- **CLO4 – Quản lý dự án & bảo vệ**: Quản lý mã nguồn chuyên nghiệp bằng Git/GitHub (branch, Conventional Commits, PR & Review), chia kế hoạch theo 8 tuần, viết báo cáo định kỳ, chuẩn bị slide và sẵn sàng demo + phản biện về kiến trúc MVC, CSDL và phân quyền.

---

## 2. Lựa chọn công nghệ

### 2.1. So sánh 2 phương án ASP.NET MVC

| Tiêu chí | Phương án 1: **ASP.NET Core 8.0 MVC (.NET 8 LTS)** *(Đề xuất chính)* | Phương án 2: **ASP.NET MVC 5 (.NET Framework 4.8)** *(Phương án dự phòng)* |
|---|---|---|
| Vòng đời hỗ trợ | LTS hiện đại, tiếp tục được Microsoft bảo trì dài hạn | Công nghệ cũ (legacy), chỉ bảo trì bảo mật |
| Nền tảng & công cụ | Visual Studio 2022, VS Code, `dotnet` CLI, chạy được CI trên GitHub Actions | Chỉ chạy trên Windows + Visual Studio bản đầy đủ |
| Mô hình MVC | Chuẩn MVC (Controller, Razor View, Model, ViewModel, Routing, Area) | Chuẩn MVC (tương tự về khái niệm) |
| ORM & CSDL | Entity Framework Core 8 (Code-First + Migrations) + SQL Server / LocalDB | Entity Framework 6 + SQL Server / LocalDB |
| Bảo mật & Auth | Tích hợp sẵn Cookie Auth, `[Authorize(Roles="Admin")]`, Anti-Forgery, DI | Cần cấu hình OWIN / System.Web phức tạp hơn |
| Kiểm thử tự động | Dễ viết unit/integration test với xUnit + `WebApplicationFactory` | Khó viết integration test do phụ thuộc `System.Web` |

### 2.2. Quyết định kỹ thuật chính

- **Framework chính**: **ASP.NET Core 8.0 MVC (.NET 8 LTS)** — đảm bảo đúng chuẩn mô hình ASP.NET MVC yêu cầu môn học, đồng thời sạch sẽ, dễ cài đặt, dễ kiểm thử tự động và dễ bảo vệ khi phản biện. *(Nếu giảng viên bắt buộc dùng .NET Framework 4.8 / ASP.NET MVC 5, toàn bộ thiết kế CSDL 3 bảng, Use Case và MVC trong `docs/` vẫn giữ nguyên và có thể chuyển đổi tương ứng ở Tuần 1.)*
- **Cơ sở dữ liệu**: **Microsoft SQL Server** (LocalDB hoặc SQL Server Express) với 3 bảng `Users`, `Categories`, `Places`.
- **ORM**: **Entity Framework Core 8** (Code-First Migrations + Seed Data).
- **Xác thực & phân quyền**: **ASP.NET Core Cookie Authentication** kết hợp `[Authorize(Roles = "Admin")]` và mã hóa mật khẩu bằng **BCrypt (`BCrypt.Net-Next`, work factor = 12)** — giữ đúng cấu trúc 3 bảng CSDL thay vì sinh thêm 7 bảng của ASP.NET Identity.
- **Giao diện (UI)**: **Razor Views + Bootstrap 5** (responsive mobile-first, dùng tốt trên điện thoại và máy tính).
- **Kiểm thử**: **xUnit** (Unit/Integration tests) + kiểm thử thủ công theo kịch bản trong [docs/06-ke-hoach-kiem-thu.md](docs/06-ke-hoach-kiem-thu.md).

---

## 3. Tính năng chính

### Khu vực công khai (Khách truy cập & Người dùng)
- Trang chủ giới thiệu du lịch Nha Trang và danh sách địa điểm nổi bật.
- Danh sách địa điểm có lọc theo loại hình (`Categories`) và phân trang.
- Trang chi tiết địa điểm (hình ảnh, mô tả, địa chỉ, giờ mở cửa, giá vé tham khảo, địa điểm liên quan).
- Tìm kiếm theo từ khóa tiếng Việt kết hợp lọc theo danh mục; hiển thị thông báo thân thiện khi không có kết quả.
- Giao diện tương thích tốt trên điện thoại di động (responsive navbar, card layout, form dễ thao tác).

### Khu vực tài khoản & quản trị (Admin)
- Đăng nhập / Đăng xuất an toàn với Cookie `HttpOnly` và mật khẩu hash BCrypt.
- Bảo vệ toàn bộ khu vực `/Admin/*` bằng phân quyền vai trò `Admin` (chưa đăng nhập chuyển hướng Login; tài khoản `User` thường bị từ chối truy cập HTTP 403).
- Dashboard quản trị thống kê nhanh số lượng địa điểm, danh mục, lượt xem.
- Quản lý danh mục loại địa điểm (`Categories`): Xem, Thêm, Sửa, Xóa (chặn xóa khi còn địa điểm thuộc danh mục).
- Quản lý địa điểm du lịch (`Places`): Xem, Thêm, Sửa, Xóa kèm upload ảnh có kiểm tra định dạng & dung lượng.

---

## 4. Cách chạy nhanh

> **Trạng thái hiện tại**: Khung solution ASP.NET Core 8.0 MVC (`NhaTrangTravel.sln`, `src/NhaTrangTravel.Web`, `tests/NhaTrangTravel.Tests`) đã được khởi tạo. Tầng CSDL 3 bảng (`ApplicationDbContext`, EF Core Migrations, BCrypt) và dữ liệu mẫu (`DbSeeder`) sẽ được hoàn thiện tiếp ở PR #3 và PR #4 theo [Kế hoạch 8 tuần](docs/05-ke-hoach-8-tuan.md).

### Yêu cầu môi trường
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (hoặc .NET SDK mới hơn có sẵn runtime `Microsoft.AspNetCore.App 8.0.x`)
- **SQL Server Express** (khuyến nghị cài đặt SQL Server 2019/2022 Express với instance mặc định `.\SQLEXPRESS`, hoặc dùng SQL Server LocalDB `(localdb)\mssqllocaldb`)
- Công cụ **EF Core CLI (`dotnet-ef`)** cài toàn cục để chạy Migrations từ PR #3:
  ```bash
  dotnet tool install --global dotnet-ef
  ```
- Visual Studio 2022 (workload *ASP.NET and web development*) hoặc VS Code + C# Dev Kit
- Git

### Các bước chạy cục bộ
```bash
# 1. Clone repository
git clone https://github.com/trunglmtech/webdulich.git
cd webdulich

# 2. Cài đặt EF Core CLI toàn cục (nếu máy chưa có)
dotnet tool install --global dotnet-ef

# 3. Cấu hình chuỗi kết nối SQL Server
# Mặc định appsettings.json trỏ tới instance SQL Server Express (.\SQLEXPRESS).
# Nếu muốn ghi đè cục bộ, sao chép src/NhaTrangTravel.Web/appsettings.Development.example.json
# thành appsettings.Development.json (file này đã được .gitignore bỏ qua) hoặc dùng User Secrets:
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=NhaTrangTravelDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true" --project src/NhaTrangTravel.Web

# 4. Build và chạy bộ kiểm thử tự động
dotnet build
dotnet test

# 5. Áp dụng Migration để tạo CSDL 3 bảng (Users, Categories, Places) và nạp dữ liệu mẫu (sau PR #3 & PR #4)
dotnet ef database update --project src/NhaTrangTravel.Web

# 6. Chạy ứng dụng
dotnet run --project src/NhaTrangTravel.Web
```

---

## 5. Cấu trúc thư mục dự kiến

```text
webdulich/
├── .github/
│   ├── ISSUE_TEMPLATE/
│   │   ├── bug_report.md               # Mẫu báo lỗi
│   │   └── feature_request.md          # Mẫu đề xuất tính năng / đầu việc
│   └── pull_request_template.md        # Mẫu Pull Request & checklist review
├── docs/
│   ├── 01-phan-tich-yeu-cau.md         # Yêu cầu FR/NFR, Actor, ma trận truy vết CLO
│   ├── 02-thiet-ke-csdl.md             # Thiết kế CSDL 3 bảng SQL Server & ERD Mermaid
│   ├── 03-thiet-ke-kien-truc-mvc.md    # Kiến trúc MVC, phân quyền & bảo mật
│   ├── 04-use-case.md                  # Sơ đồ & đặc tả chi tiết Use Case (UC-01..UC-12)
│   ├── 05-ke-hoach-8-tuan.md           # Lộ trình 8 tuần & phân công harness/model
│   ├── 06-ke-hoach-kiem-thu.md         # Kế hoạch & bộ Test Case (Positive/Negative/Security)
│   └── 07-quy-trinh-lam-viec-va-review.md # Quy trình Git, Conventional Commits & Review
├── src/                                # (Khởi tạo từ Tuần 1)
│   └── NhaTrangTravel.Web/             # Project ASP.NET Core 8 MVC
│       ├── Areas/Admin/                # Khu vực quản trị (Controllers, Views)
│       ├── Controllers/                # HomeController, PlacesController, AccountController
│       ├── Data/                       # ApplicationDbContext, Migrations, DbSeeder
│       ├── Models/                     # Entities (User, Category, Place) & ViewModels
│       ├── Services/                   # PasswordHasher, FileUploadService, PlaceService
│       ├── Views/                      # Razor Views công khai & Shared Layout
│       └── wwwroot/                    # CSS, JS, thư viện Bootstrap, thư mục uploads/
├── tests/                              # (Khởi tạo từ Tuần 1)
│   └── NhaTrangTravel.Tests/           # Project kiểm thử tự động (xUnit)
├── .gitignore                          # Cấu hình bỏ qua file build/secrets .NET
└── README.md                           # Tài liệu tổng quan dự án
```

---

## 6. Mục lục tài liệu đồ án

| STT | Tài liệu | Nội dung chính |
|---|---|---|
| 1 | [docs/01-phan-tich-yeu-cau.md](docs/01-phan-tich-yeu-cau.md) | Phân tích yêu cầu chức năng (FR), phi chức năng (NFR), Actor, danh sách UC và ma trận truy vết CLO |
| 2 | [docs/02-thiet-ke-csdl.md](docs/02-thiet-ke-csdl.md) | Thiết kế chi tiết 3 bảng `Users`, `Categories`, `Places` trên SQL Server và sơ đồ ERD Mermaid |
| 3 | [docs/03-thiet-ke-kien-truc-mvc.md](docs/03-thiet-ke-kien-truc-mvc.md) | Kiến trúc ASP.NET MVC, luồng request, xác thực/phân quyền và cơ chế bảo mật |
| 4 | [docs/04-use-case.md](docs/04-use-case.md) | Sơ đồ Use Case tổng quát & đặc tả chi tiết từng UC (UC-01 đến UC-12) |
| 5 | [docs/05-ke-hoach-8-tuan.md](docs/05-ke-hoach-8-tuan.md) | Kế hoạch chi tiết 8 tuần, phân công harness/model, nhánh Git, PR và deliverable |
| 6 | [docs/06-ke-hoach-kiem-thu.md](docs/06-ke-hoach-kiem-thu.md) | Kế hoạch kiểm thử và 28 Test Case mẫu (Positive, Negative, Security) |
| 7 | [docs/07-quy-trinh-lam-viec-va-review.md](docs/07-quy-trinh-lam-viec-va-review.md) | Quy trình Issue → Branch → Commit → PR → Review bắt buộc bởi AGY (Opus 5.5) |

---

## 7. Quy ước phân công thực hiện (AI Harness & Model)

Dự án được thực hiện bởi **1 sinh viên** với sự hỗ trợ của các công cụ AI theo quy định phân vai rõ ràng:

| Phạm vi công việc | Harness & Model |
|---|---|
| Lập kế hoạch, khung dự án, tài liệu phân tích – thiết kế & **Review toàn bộ PR** | **AGY – Opus 5.5** |
| Coding nhẹ (CRUD đơn giản, Razor View, Form, CSS responsive, Seed data) | **OpenCode 2 – DeepSeek V4.1 Flash 1017** |
| Coding chuyên sâu (kiến trúc MVC, tầng dữ liệu, Auth/phân quyền, bảo mật, Migrations, logic phức tạp) | **AGY – Neon** |

Chi tiết quy trình phối hợp và tiêu chí merge xem tại [docs/07-quy-trinh-lam-viec-va-review.md](docs/07-quy-trinh-lam-viec-va-review.md).

---

## 8. Skill thiết kế giao diện

Skill **`ui-ux-pro-max`** (kèm bộ skill thiết kế `design`, `design-system`, `ui-styling`, `brand`, `slides`, `banner-design`) được **cài global trên máy dev**, không nằm trong repo (repo public, không chứa nội dung bên thứ ba). Đường dẫn theo từng harness:

- **AGY / Antigravity**: `%USERPROFILE%\.agents\skills\`
- **OpenCode**: `%USERPROFILE%\.opencode\skills\` (nội dung như nhau, dùng bản nào cũng được)

> **Mọi thay đổi giao diện (View Razor, CSS, layout, trang mới, sửa UI, responsive) đều PHẢI dùng skill này** trước khi bắt đầu. Quy tắc chi tiết nằm trong [AGENTS.md](AGENTS.md).

Lấy DESIGN SYSTEM cho một trang (ví dụ với Antigravity; OpenCode đổi `.agents` thành `.opencode`):

```bash
python "%USERPROFILE%\.agents\skills\ui-ux-pro-max\scripts\search.py" "trang danh sách địa điểm du lịch" --design-system -p "NhaTrangTravel"
```

Tra cứu thêm theo lĩnh vực hoặc stack:

```bash
python "%USERPROFILE%\.agents\skills\ui-ux-pro-max\scripts\search.py" "hero section" --domain ux
python "%USERPROFILE%\.agents\skills\ui-ux-pro-max\scripts\search.py" "category card" --domain style
python "%USERPROFILE%\.agents\skills\ui-ux-pro-max\scripts\search.py" "heading" --domain typography
python "%USERPROFILE%\.agents\skills\ui-ux-pro-max\scripts\search.py" "navbar" --stack html-tailwind
```

**Cài lại skill trên máy khác** (cần Python 3 + Node):

```bash
uipro init --ai antigravity --global
uipro init --ai opencode --global
```

**Yêu cầu môi trường**: cần **Python 3** (đã cài trên máy dev). Nếu lệnh `python` không chạy (một số shell cũ chưa nạp lại PATH), dùng đường dẫn đầy đủ tới `python.exe`, ví dụ `%LOCALAPPDATA%\Programs\Python\Python312\python.exe`.
