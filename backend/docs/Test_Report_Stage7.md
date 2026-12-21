# Biên bản Kiểm thử Toàn luồng (Bước 7) — Hệ thống thi TOEIC Reading

- **Sinh viên thực hiện:** `2380601873`
- **Môi trường kiểm thử:**
  - Backend: ASP.NET Boilerplate 10.2.0 / .NET 9.0 (`http://localhost:5000`)
  - CSDL: Microsoft SQL Server (`localhost` / `TOEICDb`)
  - Frontend: Flutter 3.50.1 (`frontend/`)

---

## 1. Bảng kết quả kiểm thử tự động toàn luồng (10/10 PASS)

| Mã TC | Hạng mục kiểm thử | Kết quả | Chi tiết xác minh thực tế |
| :-: | :--- | :-: | :--- |
| **TC01** | Phân quyền & đăng nhập 2 chiều | **PASS** | Chặn tài khoản Sinh viên (`2380601873`) vào Web Giảng viên; chặn tài khoản Giảng viên & MSSV < 10 ký tự vào App Sinh viên; Giảng viên đăng nhập chuyển thẳng `/Exams`; 3 SV demo đăng nhập cấp JWT hợp lệ. |
| **TC02** | Import file Word cố tình sai | **PASS** | Upload `2380601873_TOEIC_Test_Invalid_Sample.docx` báo đầy đủ tất cả lỗi trong 1 lần (thiếu đáp án D ở Q102, sai `ANS=E` ở Q103, trùng nội dung Q104 với Q101, trùng STT, sai `SHUFFLE_Q=1` ở Part 6, thiếu câu 101–200). Truy vấn SQL Server xác nhận **0 bản ghi** được ghi vào CSDL. |
| **TC03** | Sửa lỗi trực tiếp & Commit 1 Transaction | **PASS** | Upload đề 100 câu cố tình thiếu đáp án D ở Q102 → giữ bản tạm trên bộ nhớ (0 ghi DB) → sửa bổ sung đáp án D ngay trên màn hình lỗi (`0 lỗi còn lại`) → bấm `CommitDraft` lưu trọn vẹn **100 câu** trong 1 transaction. |
| **TC04** | Xem trước, sửa có kiểm hợp lệ & xóa trước xuất bản | **PASS** | Chặn hành vi bật `SHUFFLE_A=1` trên câu chèn `[1]–[4]` (Q163); cho phép sửa hợp lệ Q101; xóa mềm đề Nháp thành công trước khi xuất bản. |
| **TC05** | Hoán vị cố định giữ đúng đáp án gốc (100/100) | **PASS** | Kiểm chứng trực tiếp SQL bảng `PublishedExamQuestions` & `PublishedQuestionOptions`: Part 5 trộn vị trí **30/30 câu** & đảo thứ tự đáp án; Part 6 (16/16) & Part 7 (54/54) giữ nguyên 100% thứ tự câu; Q163 & Q171 cố định `[1]–[4]`; **100/100 đáp án đúng (`IsCorrect=1`) khớp chính xác nội dung đáp án gốc**. |
| **TC06** | Bảo mật API đang thi & đồng hồ máy chủ | **PASS** | JSON đề thi trả về App Sinh viên hoàn toàn không chứa `isCorrect` hay `hint`. Thoát ra vào lại sau 2 giây vẫn trả cùng `AttemptId`, `ExpiresAtUtc` giữ nguyên, `RemainingSeconds` đếm tiếp (`4500s -> 4497s`). |
| **TC07** | Chọn, hủy chọn đáp án & chấm điểm tự động | **PASS** | SV `2380601873` chọn 81 câu, hủy chọn 1 câu (`null` → còn 80), nộp bài: server tự chấm chính xác **50 đúng / 30 sai / 20 bỏ qua → Điểm `50 / 100`** (không quy đổi thang 495). |
| **TC08** | Hết giờ tự động thu bài & khóa quyền chọn | **PASS** | SV `2380601874` chọn 10 câu (6 đúng, 4 sai), mô phỏng hết 75 phút trên DB → gọi API chọn thêm đáp án bị **khóa (`locked=true`, `autoSubmitted=true`, `remainingSeconds=0`)**, tự chấm giữ nguyên **6 đúng / 4 sai / 90 bỏ qua** (`Status = AutoSubmitted`). |
| **TC09** | Bảo vệ đề đã xuất bản / đã có lượt thi | **PASS** | Gửi yêu cầu xóa đề `TOEIC Reading Test 03` khi đã có 3 lượt làm bài bị từ chối, `IsDeleted` vẫn bằng `0`. |
| **TC10** | Thống kê & Top 10 câu sai theo Câu gốc | **PASS** | Trang `/Exams/Statistics` hiển thị đúng **3 lượt** (2 nộp tay • 1 hết giờ tự nộp), ánh xạ chính xác **Câu gốc 101** (dù đã bị trộn vị trí ở Part 5) và **Câu gốc 136** đứng đầu Top 10 với `3/3 (100% sai)`, tách riêng số lượt **Bỏ qua**. |

---

## 2. Kết quả kiểm định Flutter (`frontend/`)

- `flutter analyze`: **No issues found** (0 lỗi, 0 cảnh báo).
- `flutter test`: **All tests passed** (kiểm tra màn hình đăng nhập Sinh viên & validation MSSV tối thiểu 10 ký tự).
