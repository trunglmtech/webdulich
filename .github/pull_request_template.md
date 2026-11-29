## Mục tiêu PR
<!-- Mô tả ngắn gọn PR này giải quyết việc gì và thuộc Tuần mấy trong kế hoạch 8 tuần -->

- **Tuần thực hiện**: Tuần ...
- **Issue liên quan**: Closes #<!-- điền số Issue nếu có -->
- **Harness / Model thực hiện**: <!-- Chọn 1: AGY (Opus 5.5) | AGY (Neon) | OpenCode 2 (DeepSeek V4.1 Flash 1017) -->

---

## Danh sách thay đổi chính
- [ ] ...
- [ ] ...

---

## Quyết định kỹ thuật & Lưu ý (nếu có)
<!-- Ghi rõ các quyết định kiến trúc, schema, thư viện mới hoặc rủi ro cần reviewer lưu ý -->

---

## Kiểm thử & Xác minh
- **Lệnh đã chạy**:
  - `dotnet build` *(Pass / Chưa áp dụng)*
  - `dotnet test` *(Pass / Chưa áp dụng)*
- **Test Case liên quan** (`docs/06-ke-hoach-kiem-thu.md`): <!-- vd: TC-01, TC-03, TC-19, TC-20 -->
- **Kiểm tra Responsive Mobile (`375px`)**: *(Đã kiểm tra / Không áp dụng)*

---

## Ảnh chụp màn hình (bắt buộc nếu có thay đổi UI)
<!-- Dán ảnh Desktop & Mobile tại đây nếu PR sửa View/CSS -->

---

## Checklist trước khi yêu cầu Review (AGY – Opus 5.5)
- [ ] Đúng phạm vi đầu việc, không sửa tệp ngoài phạm vi (không sửa `.agents/hooks.json`, `.agents/.gitignore`; không đụng nội dung skill trong `.agents/skills/`).
- [ ] Commit message tuân thủ chuẩn **Conventional Commits**.
- [ ] Không commit file build (`bin/`, `obj/`), `.vs/` hay secrets cục bộ (`appsettings.Development.json`).
- [ ] (Nếu có code Admin/Form) Đã kiểm tra `[Authorize(Roles = "Admin")]`, Anti-Forgery Token và ViewModel validation.
- [ ] Nếu PR có thay đổi giao diện: đã đọc `ui-ux-pro-max/SKILL.md` trong skill cài global (`%USERPROFILE%\.agents\skills\` cho AGY, `%USERPROFILE%\.opencode\skills\` cho OpenCode) và chạy `search.py --design-system` (dán tóm tắt design system vào PR).
- [ ] Đã sẵn sàng cho **AGY (Opus 5.5)** review trước khi merge vào `main`.
