---
name: Báo lỗi (Bug Report)
about: Ghi nhận lỗi phát hiện trong quá trình phát triển hoặc kiểm thử (CLO3)
title: "fix(<scope>): <mô tả ngắn gọn lỗi>"
labels: bug
assignees: ''
---

## Mô tả lỗi
<!-- Mô tả rõ lỗi đang xảy ra và ảnh hưởng tới chức năng nào -->

## Liên kết Test Case / Use Case
- **Mã Test Case**: <!-- vd: TC-15 -->
- **Mã Use Case**: <!-- vd: UC-10 -->
- **Mức độ nghiêm trọng**: <!-- Nghiêm trọng (Security/Crash) | Trung bình | Nhỏ (UI) -->

## Các bước tái hiện lỗi
1. Truy cập đường dẫn `...`
2. Nhập dữ liệu `...`
3. Nhấn nút `...`
4. Quan sát lỗi xảy ra

## Kết quả mong đợi
<!-- Hệ thống đáng lẽ phải xử lý như thế nào? -->

## Kết quả thực tế
<!-- Hệ thống hiện đang làm gì? Dán thông báo lỗi hoặc ảnh chụp màn hình -->

## Môi trường
- OS / Trình duyệt: <!-- vd: Windows 11 / Chrome 130 (Mobile 375px) -->
- Nhánh / Commit hiện tại: <!-- vd: main @ abc1234 -->

## Đề xuất phân công sửa lỗi
- [ ] **AGY (Neon)** — lỗi kiến trúc, dữ liệu, bảo mật, phân quyền, logic phức tạp
- [ ] **OpenCode 2 (DeepSeek V4.1 Flash 1017)** — lỗi UI, Razor View, CSS responsive, form đơn giản
- [ ] **AGY (Opus 5.5)** — review PR sửa lỗi trước khi merge
