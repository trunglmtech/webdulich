# AGENTS.md - Hướng dẫn cho AI Agent

## 1. Giới thiệu

Repository này là đồ án **Website giới thiệu du lịch Nha Trang**, xây dựng bằng **ASP.NET Core 8 MVC** (Razor Views + Bootstrap 5, EF Core 8, SQL Server).

Trước khi viết code, hãy đọc tài liệu trong `docs/` để nắm yêu cầu, thiết kế CSDL, kiến trúc MVC và quy trình review:

- `docs/01-phan-tich-yeu-cau.md`
- `docs/02-thiet-ke-csdl.md`
- `docs/03-thiet-ke-kien-truc-mvc.md`
- `docs/04-use-case.md`
- `docs/05-ke-hoach-8-tuan.md`
- `docs/06-ke-hoach-kiem-thu.md`
- `docs/07-quy-trinh-lam-viec-va-review.md`

---

## 2. QUY TẮC BẮT BUỘC VỀ GIAO DIỆN

> **Mọi công việc liên quan giao diện — View Razor, CSS, layout, trang mới, sửa UI, responsive — PHẢI áp dụng skill `ui-ux-pro-max` trước khi bắt đầu.**

1. **Đọc skill trước khi code**: đọc `.agents/skills/ui-ux-pro-max/SKILL.md` (bản OpenCode tương đương: `.opencode/skills/ui-ux-pro-max/SKILL.md`).
2. **Lấy DESIGN SYSTEM bắt buộc** — chạy tại thư mục gốc repo:

   ```bash
   python .agents/skills/ui-ux-pro-max/scripts/search.py "<mô tả trang>" --design-system -p "NhaTrangTravel"
   ```

   Kết quả trả về pattern, style, colors, typography, hiệu ứng, anti-patterns và checklist. **Phải tuân theo kết quả này.**

   Nếu lệnh `python` không chạy (một số shell cũ chưa nạp lại PATH sau khi cài Python), dùng đường dẫn đầy đủ:

   ```text
   %LOCALAPPDATA%\Programs\Python\Python312\python.exe
   ```

3. **Tuân thủ pre-delivery checklist** trong kết quả:
   - Không dùng emoji làm icon — dùng SVG (Heroicons/Lucide).
   - Contrast chữ tối thiểu **4.5:1**.
   - Focus state rõ ràng cho điều hướng bàn phím.
   - Tôn trọng `prefers-reduced-motion`.
   - Responsive đủ 4 breakpoint: **375px / 768px / 1024px / 1440px**.
   - Các mục còn lại trong checklist của kết quả (cursor-pointer, hover transition 150–300ms, ...).

4. **Tra cứu thêm khi cần** (trang cụ thể, thành phần, stack):

   ```bash
   python .agents/skills/ui-ux-pro-max/scripts/search.py "<từ khóa>" --domain ux
   python .agents/skills/ui-ux-pro-max/scripts/search.py "<từ khóa>" --domain style
   python .agents/skills/ui-ux-pro-max/scripts/search.py "<từ khóa>" --domain typography
   python .agents/skills/ui-ux-pro-max/scripts/search.py "<từ khóa>" --stack html-tailwind
   ```

   (Dùng `--stack` phù hợp với công nghệ thực tế của trang; dự án dùng Bootstrap 5 + Razor.)

5. **Không tự bịa màu/font ngoài design system đã chọn.** Nếu buộc phải lệch, ghi rõ lý do trong mô tả PR.

6. **Dán tóm tắt design system** (pattern/style/colors/typography + checklist đã kiểm) vào PR có thay đổi giao diện.

---

## 3. Quy tắc chung

- Commit message theo **Conventional Commits** (`feat:`, `fix:`, `docs:`, `chore:`, ...).
- **Không sửa** `.agents/hooks.json` và `.agents/.gitignore` (do Orchestrator quản lý).
- **Không commit** `bin/`, `obj/`, `.vs/`, secrets cục bộ (`appsettings.Development.json`, `.env`).
- Mọi PR phải được review trước khi merge vào `main`; giữ thay đổi đúng phạm vi đầu việc.
- Không sửa code C# ngoài phạm vi task được giao.

---

## 4. Vị trí skill

Skill `ui-ux-pro-max` (kèm bộ skill thiết kế: `design`, `design-system`, `ui-styling`, `brand`, `slides`, `banner-design`) có sẵn ở **2 nơi, nội dung như nhau**:

| Môi trường | Thư mục |
|---|---|
| AGY / Antigravity | `.agents/skills/` |
| OpenCode | `.opencode/skills/` |

Dùng bản nào cũng được; khi cập nhật/xem tài liệu hãy dùng đúng bản của môi trường đang chạy.

**Yêu cầu môi trường**: Python 3 (đã cài trên máy dev — Python 3.12.10) và CLI `uipro` (2.15.0) nếu cần cài lại skill.
