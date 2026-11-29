# 07. Quy Trình Làm Việc Git/GitHub, Phân Công Harness/Model & Review PR

Tài liệu quy định chuẩn làm việc chuyên nghiệp cho đồ án cá nhân sử dụng Git/GitHub (đáp ứng **CLO4**) kết hợp cơ chế phân công rõ ràng giữa các harness/model AI và quy trình review bắt buộc trước khi merge vào `main`.

---

## 1. Quy định phân công Harness / Model (bắt buộc tuân thủ)

| Vai trò | Harness & Model | Loại công việc được giao | Ví dụ cụ thể |
|---|---|---|---|
| **Planner & Main Reviewer** | **AGY – Opus 5.5** | Mọi kế hoạch, khung tài liệu, phân tích – thiết kế, báo cáo, slide và **review 100% các Pull Request** trước khi merge | Tài liệu `docs/*`, phân chia Issue/PR tuần, rà soát bảo mật/kiến trúc trên mọi PR, kiểm định kết quả test |
| **Light Coding Worker** | **OpenCode 2 – DeepSeek V4.1 Flash 1017** | Coding nhẹ, giao diện và dữ liệu mẫu | Razor Views (`.cshtml`), Form Bootstrap 5, CSS responsive, CRUD view đơn giản, `DbSeeder` dữ liệu mẫu Nha Trang |
| **Deep Coding Worker** | **AGY – Neon** | Coding chuyên sâu, kiến trúc, dữ liệu và bảo mật | Khởi tạo ASP.NET Core 8 MVC solution, `ApplicationDbContext` + Fluent API + Migrations, Cookie Auth, BCrypt, `[Authorize(Roles="Admin")]`, `LocalFileUploadService` (magic bytes), tìm kiếm/phân trang, Automated Tests |

> **Quy tắc vàng**: **MỌI Pull Request (dù là tài liệu, giao diện hay backend) ĐỀU PHẢI có bước Review đầy đủ của AGY (Opus 5.5) trước khi merge vào `main`.** Không push trực tiếp code lên `main`.

---

## 2. Luồng làm việc chuẩn (Issue → Branch → Commit → PR → Review → Merge)

```mermaid
flowchart LR
    A["1. Tạo GitHub Issue\n(feature_request / bug_report)"] --> B["2. Tạo nhánh riêng từ main\n(feat/*, fix/*, docs/*, test/*)"]
    B --> C["3. Thực hiện đúng Harness/Model\n& commit theo Conventional Commits"]
    C --> D["4. Chạy build & test cục bộ\n(dotnet build / dotnet test)"]
    D --> E["5. Mở Pull Request vào main\n(điền đủ PR template + Closes #id)"]
    E --> F["6. AGY (Opus 5.5) Review\ntheo Checklist"]
    F -->|Cần chỉnh sửa| C
    F -->|Đạt chuẩn| G["7. Merge vào main\n(Squash/Merge) & xóa nhánh"]
```

### Bước 1: Tạo Issue trước khi code
- Sử dụng mẫu `.github/ISSUE_TEMPLATE/feature_request.md` cho đầu việc mới hoặc `bug_report.md` cho lỗi phát hiện khi kiểm thử.
- Mỗi Issue ghi rõ: tuần thực hiện, phạm vi file dự kiến, tiêu chí hoàn thành (Acceptance Criteria) và harness/model chịu trách nhiệm.

### Bước 2: Quy ước đặt tên nhánh (Branch Naming)
Luôn tách nhánh mới từ `main` mới nhất (`git pull origin main`):

| Tiền tố | Mục đích | Ví dụ |
|---|---|---|
| `feat/` | Tính năng mới | `feat/init-mvc-solution`, `feat/auth-rbac-security` |
| `fix/` | Sửa lỗi sau kiểm thử hoặc bug | `fix/upload-magic-bytes`, `fix/mobile-navbar-overflow` |
| `docs/` | Tài liệu, báo cáo, README | `docs/plan`, `docs/test-execution-report` |
| `style/` | Chỉnh CSS, giao diện responsive | `style/mobile-responsive-polish` |
| `test/` | Viết hoặc bổ sung kiểm thử | `test/integration-security-suite` |
| `chore/` | Cấu hình dự án, `.gitignore`, template | `chore/github-templates` |

*(Trường hợp chạy qua phiên quản lý tự động như Orchestrator, nhánh có thể mang namespace phiên, ví dụ `ao/clo-docs/plan`, miễn giữ tách biệt rõ với `main`.)*

### Bước 3: Quy ước Commit (Conventional Commits)
Cú pháp bắt buộc:
```text
<type>(<scope>): <mô tả ngắn gọn bằng tiếng Anh, viết thường, không dấu chấm cuối>
```
- **Các `<type>` chuẩn**: `feat`, `fix`, `docs`, `style`, `refactor`, `test`, `chore`.
- **Các `<scope>` gợi ý**: `core`, `db`, `seed`, `auth`, `places`, `categories`, `admin`, `search`, `upload`, `ui`, `security`, `testing`, `plan`, `readme`, `github`.
- **Ví dụ commit tốt**:
  - `docs(plan): add 8-week roadmap with harness/model assignments`
  - `feat(db): add 3-table SQL Server schema and EF Core initial migration`
  - `feat(auth): implement Cookie authentication and BCrypt password hashing`
  - `fix(upload): reject spoofed file extensions using magic bytes check`
  - `test(security): add unauthorized access tests for /Admin routes`
- **Nguyên tắc commit sạch**:
  - Mỗi commit tập trung vào 1 thay đổi logic nhỏ, dễ đọc diff và dễ revert.
  - Tuyệt đối **không commit** file nhạy cảm (`appsettings.Development.json`, mật khẩu thật, `bin/`, `obj/`, `.vs/`).
  - Không sửa thư mục `.agents/`.

### Bước 4: Mở Pull Request vào `main`
- Điền đầy đủ mẫu `.github/pull_request_template.md`: mục tiêu, liên kết Issue (`Closes #...`), danh sách file thay đổi, harness/model thực hiện, kết quả kiểm thử (lệnh đã chạy + test case liên quan) và ảnh chụp giao diện (nếu có thay đổi UI).
- Giữ PR gọn gàng (tránh gộp nhiều chức năng không liên quan vào một PR khổng lồ).

---

## 3. Checklist Review bắt buộc của AGY (Opus 5.5)

Trước khi phê duyệt một PR để merge, **AGY (Opus 5.5)** phải kiểm tra lần lượt 5 nhóm tiêu chí sau:

### 3.1. Phạm vi & Kiến trúc MVC
- [ ] Thay đổi bám sát đúng Issue/Tuần trong kế hoạch, không làm lan man ngoài phạm vi.
- [ ] Phân tách rõ **Entity** và **ViewModel** (không bind trực tiếp Entity từ form POST).
- [ ] Controller gọn gàng, nghiệp vụ nặng và xử lý file/hash được đặt trong lớp `Services/`.
- [ ] Đúng cấu trúc CSDL **3 bảng** (`Users`, `Categories`, `Places`), không tự ý thêm bảng thừa phá vỡ CLO2.

### 3.2. Bảo mật & Phân quyền (Ưu tiên cao nhất)
- [ ] Mọi Controller trong `/Admin` đều kế thừa `AdminBaseController` có `[Authorize(Roles = "Admin")]`.
- [ ] Mọi action `POST` đều được bảo vệ bởi Anti-Forgery Token (CSRF).
- [ ] Mật khẩu luôn băm bằng **BCrypt** (không lưu plaintext, không log mật khẩu).
- [ ] Không có `@Html.Raw(...)` trên dữ liệu người dùng nhập (chống XSS).
- [ ] Không có truy vấn SQL nối chuỗi (100% EF Core LINQ tham số hóa, chống SQLi).
- [ ] Upload ảnh kiểm tra đủ: dung lượng `≤ 5MB`, whitelist extension, MIME, magic bytes và đổi tên sang `GUID`.
- [ ] `Login` kiểm tra `Url.IsLocalUrl(returnUrl)` trước khi chuyển hướng.

### 3.3. Chất lượng mã nguồn & CSDL
- [ ] Cột văn bản tiếng Việt dùng `NVARCHAR`; có đủ ràng buộc `NOT NULL`, `UNIQUE`, `FK (Restrict)`.
- [ ] Validation hiển thị thông báo tiếng Việt rõ ràng ở cả client và server (`ModelState.IsValid`).
- [ ] Không commit tệp build (`bin/`, `obj/`), tệp cá nhân (`.vs/`, `*.user`) hoặc secrets cục bộ.

### 3.4. Giao diện & Trải nghiệm (nếu có thay đổi View/CSS)
- [ ] Hiển thị tốt trên màn hình điện thoại (`375px`) và desktop (`1366px`), không cuộn ngang.
- [ ] Có xử lý trạng thái rỗng (không có kết quả tìm kiếm / danh mục trống) và trang lỗi 404/403 thân thiện.

### 3.5. Kiểm thử & Tài liệu
- [ ] `dotnet build` và `dotnet test` chạy thành công (nếu đã có mã nguồn).
- [ ] Các Test Case liên quan trong `docs/06-ke-hoach-kiem-thu.md` đã được kiểm chứng và ghi rõ trong mô tả PR.
- [ ] Commit history sạch, đúng chuẩn Conventional Commits.

---

## 4. Tiêu chí Merge vào `main`

Một Pull Request **chỉ được phép merge vào `main`** khi thỏa mãn **đồng thời** tất cả điều kiện sau:
1. Đã được **AGY (Opus 5.5)** review và xác nhận đạt checklist (không còn lỗi bảo mật/chức năng nghiêm trọng).
2. Mọi góp ý review đã được xử lý và kiểm tra lại.
3. Không xung đột merge (`merge conflict`) với `main`.
4. Kết quả build và kiểm thử liên quan đều **Pass**.
5. Sinh viên (chủ repo) xác nhận cuối cùng và bấm Merge, sau đó xóa nhánh feature đã merge để giữ repository gọn sạch.
