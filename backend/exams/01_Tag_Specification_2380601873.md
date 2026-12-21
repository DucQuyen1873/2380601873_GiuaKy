# Đặc tả Quy tắc Bộ thẻ Định dạng Đề thi TOEIC Reading (`.docx`)

- **Mã sinh viên:** `2380601873`
- **Tiền tố bắt buộc của mọi thẻ:** `[2380601873_...]`
- **File đề thi chuẩn đã tạo:** [2380601873_TOEIC_Reading_Test03.docx](file:///Z:/Others/BT/KTGK/Zed/2380601873_GiuaKy/backend/exams/2380601873_TOEIC_Reading_Test03.docx)

---

## 1. Danh sách Bộ thẻ chuẩn

| STT | Thẻ | Bắt buộc | Tham số / Định dạng | Ý nghĩa |
| :-: | :--- | :-: | :--- | :--- |
| 1 | `[2380601873_EXAM]` | Có (1 lần) | `[2380601873_EXAM] <Tên đề thi>` | Tên đề thi (VD: `TOEIC Reading Test 03`) |
| 2 | `[2380601873_TIME]` | Có (1 lần) | `[2380601873_TIME] <Số phút>` | Thời gian làm bài tính bằng phút, số nguyên > 0 (mặc định `75`) |
| 3 | `[2380601873_PART]` | Có (3 lần: 5, 6, 7) | `[2380601873_PART] 5 \| 6 \| 7` | Bắt đầu phần thi Part 5, Part 6 hoặc Part 7 |
| 4 | `[2380601873_GROUP]` | Có ở Part 6 & 7 | `[2380601873_GROUP] <Mã nhóm> \| <Dòng dẫn>` | Mở một nhóm câu hỏi dùng chung bài đọc (VD: `131-134 \| Questions 131-134 refer to the following article.`) |
| 5 | `[2380601873_ENDGROUP]` | Có ở Part 6 & 7 | `[2380601873_ENDGROUP]` | Đóng nhóm câu hỏi hiện tại |
| 6 | `[2380601873_PASSAGE]` | Có trong GROUP (1–3 lần) | `[2380601873_PASSAGE] <Loại bài đọc>` | Mở một bài đọc thuộc nhóm hiện tại (VD: `Article`, `Email`, `Form`, `Survey`, `Invoice`, `TextMessage`). Bên trong chứa văn bản, bảng Word (`<w:tbl>`) và/hoặc hình ảnh nhúng (`<w:drawing>`). |
| 7 | `[2380601873_ENDPASSAGE]` | Có theo mỗi PASSAGE | `[2380601873_ENDPASSAGE]` | Đóng bài đọc hiện tại |
| 8 | `[2380601873_Q<STT>]` | Có (100 lần: Q101–Q200) | `[2380601873_Q101] <Nội dung câu hỏi>` | Mở câu hỏi có số thứ tự `STT` (101–200). Với Part 6 có thể để trống nội dung sau thẻ. |
| 9 | `[2380601873_A]` | Có | `[2380601873_A] <Nội dung đáp án A>` | Đáp án A |
| 10 | `[2380601873_B]` | Có | `[2380601873_B] <Nội dung đáp án B>` | Đáp án B |
| 11 | `[2380601873_C]` | Có | `[2380601873_C] <Nội dung đáp án C>` | Đáp án C |
| 12 | `[2380601873_D]` | Có | `[2380601873_D] <Nội dung đáp án D>` | Đáp án D |
| 13 | `[2380601873_ANS]` | Có | `[2380601873_ANS] A \| B \| C \| D` | Đáp án đúng của câu hỏi gốc |
| 14 | `[2380601873_HINT]` | Có | `[2380601873_HINT] <Gợi ý, giải thích>` | Gợi ý/giải thích câu trả lời. **Quy tắc bắt buộc:** viết theo **nội dung đáp án**, không viết theo chữ cái `A/B/C/D` để luôn chính xác sau khi hoán vị đáp án. |
| 15 | `[2380601873_SHUFFLE_Q]` | Có | `[2380601873_SHUFFLE_Q] 0 \| 1` | `1`: cho phép hoán vị vị trí câu trong cùng Part (Part 5); `0`: giữ cố định vị trí câu (Part 6 & Part 7). |
| 16 | `[2380601873_SHUFFLE_A]` | Có | `[2380601873_SHUFFLE_A] 0 \| 1` | `1`: cho phép hoán vị thứ tự A/B/C/D; `0`: giữ cố định thứ tự A/B/C/D (bắt buộc `0` với câu chèn vị trí `[1]–[4]` như Q163, Q171). |
| 17 | `[2380601873_ENDQ]` | Có theo mỗi câu | `[2380601873_ENDQ]` | Đóng khối câu hỏi hiện tại |

---

## 2. Cấu trúc lồng nhau chuẩn trong file `.docx`

### 2.1. Đầu file
```text
[2380601873_EXAM] TOEIC Reading Test 03
[2380601873_TIME] 75
```

### 2.2. Part 5 (Câu hỏi độc lập: Q101–Q130)
```text
[2380601873_PART] 5
[2380601873_Q101] York Development Corporation marked the ------- of the Ford Road office complex with a ribbon-cutting ceremony.
[2380601873_A] opens
[2380601873_B] opening
[2380601873_C] opened
[2380601873_D] openly
[2380601873_ANS] B
[2380601873_HINT] Sau mạo từ "the" và trước giới từ "of" cần danh từ chỉ sự kiện khai trương: "opening".
[2380601873_SHUFFLE_Q] 1
[2380601873_SHUFFLE_A] 1
[2380601873_ENDQ]
```

### 2.3. Part 6 (Điền vào chỗ trống trong đoạn văn: Q131–Q146)
```text
[2380601873_PART] 6
[2380601873_GROUP] 131-134 | Questions 131-134 refer to the following article.
[2380601873_PASSAGE] Article
(3 September)—Five years ago, Brian Trang signed a five-year lease ... ------- (131.) ...
[2380601873_ENDPASSAGE]
[2380601873_Q131]
[2380601873_A] competitive
[2380601873_B] potential
[2380601873_C] challenging
[2380601873_D] rewarding
[2380601873_ANS] C
[2380601873_HINT] Câu sau cho biết nhà hàng ban đầu kinh doanh không thuận lợi ("didn't do well at first") nên hai năm đầu khá thử thách: "challenging".
[2380601873_SHUFFLE_Q] 0
[2380601873_SHUFFLE_A] 1
[2380601873_ENDQ]
...
[2380601873_ENDGROUP]
```

### 2.4. Part 7 (Đọc hiểu đoạn đơn / đôi / ba: Q147–Q200)
- Mỗi nhóm có **1, 2 hoặc 3** khối `[2380601873_PASSAGE] ... [2380601873_ENDPASSAGE]`.
- Bên trong khối `PASSAGE`, bộ đọc OpenXML của Backend sẽ bảo toàn:
  1. **Văn bản (Paragraphs):** định dạng in đậm/in nghiêng/xuống dòng → chuyển thành HTML sạch.
  2. **Bảng Word (Tables):** hóa đơn Q186–190, bảng báo giá Q191–195 → chuyển thành HTML `<table>`.
  3. **Hình ảnh nhúng (Drawings/Images):** Form viết tay Q147–148, chuỗi tin nhắn Q153–154 & Q172–175, Survey ô đánh dấu Q181–185, màn hình tin nhắn Raven Notifications Q196–200 → trích xuất lưu file ảnh vào `/uploads/exams/{examId}/` và ghi bảng `PassageImages`.

---

## 3. Quy tắc kiểm tra hợp lệ khi Import (Validation Rules)

Khi giảng viên upload `.docx`, hệ thống thu thập **tất cả lỗi trong một lần** (ghi rõ Part, số câu, lý do) và **không lưu bất kỳ dữ liệu nào vào SQL Server** nếu còn lỗi:

1. **Thông tin chung:** Bắt buộc có `[2380601873_EXAM]` (không rỗng) và `[2380601873_TIME]` (số nguyên dương).
2. **Đủ 3 Part & đúng phạm vi câu:**
   - Part 5: đủ 30 câu từ `101` đến `130`.
   - Part 6: đủ 16 câu từ `131` đến `146`, mỗi câu phải nằm trong `GROUP` có ít nhất 1 `PASSAGE`.
   - Part 7: đủ 54 câu từ `147` đến `200`, mỗi câu phải nằm trong `GROUP` có ít nhất 1 `PASSAGE`.
   - Tổng đủ **100 câu**, số thứ tự liên tục `101–200`, không thiếu, không thừa, không trùng số thứ tự.
3. **Đóng/mở thẻ hợp lệ:** Mọi `GROUP`, `PASSAGE`, `Q<n>` đều phải có thẻ đóng tương ứng (`ENDGROUP`, `ENDPASSAGE`, `ENDQ`); không lồng sai cấp; cảnh báo thẻ sai chính tả hoặc sai tiền tố `[2380601873_...]`.
4. **Đủ 4 đáp án & đáp án đúng hợp lệ:** Mỗi câu phải có đủ cả 4 thẻ `_A`, `_B`, `_C`, `_D` không rỗng; `_ANS` bắt buộc thuộc `{A, B, C, D}`; có `_HINT`; `_SHUFFLE_Q` và `_SHUFFLE_A` thuộc `{0, 1}`.
5. **Quy tắc hoán vị bắt buộc:**
   - Part 6 và Part 7 không được đặt `SHUFFLE_Q = 1` (vì câu hỏi gắn với vị trí/nội dung bài đọc).
   - Câu Part 7 có 4 đáp án dạng `[1]`, `[2]`, `[3]`, `[4]` bắt buộc `SHUFFLE_A = 0`.
6. **Kiểm tra trùng lặp nội dung câu hỏi:**
   - **Part 5 & Part 7:** Chuẩn hóa chữ thường + gộp khoảng trắng trên `(Nội dung câu hỏi + 4 đáp án không phân biệt thứ tự)`; nếu trùng giữa 2 câu → báo lỗi trùng lặp.
   - **Part 6:** Vì thân câu hỏi thường rỗng, xét trùng trên `(Nội dung bài đọc đã chuẩn hóa + 4 đáp án)` để tránh báo lỗi nhầm giữa các câu Part 6 khác nhau.

---

## 4. Điểm cần bạn rà soát trong `Reading v03.pdf`

Toàn bộ 100 câu trong `Reading v03.pdf` đều rõ nét, không có câu nào mất chữ hoặc không xác định được đáp án. Dưới đây là 3 chi tiết nhỏ về chính tả gốc / OCR đã được xử lý cẩn thận để bạn nắm:

1. **Câu 156, đáp án (B) (trang 13 PDF):** Bản in gốc của đề PDF viết `Mr. Taera's might be transferred to another location.` (dư `'s` trong bản in gốc). File `.docx` giữ đúng nguyên văn theo đề PDF để không tự ý sửa đề.
2. **Nhóm 164–167 (trang 16 PDF):** Tên công ty luật là **Warner and Arnes** (đã phóng to ảnh gốc để kiểm chứng; OCR dễ đọc nhầm thành `Ames`).
3. **Nhóm 186–190 (trang 24–25 PDF):** Mã hàng thứ 3 trên hóa đơn là **18S** và mã giảm giá trong email thứ hai là **15D** (đã đối chiếu ảnh gốc; OCR dễ đọc nhầm thành `188` và `150`).
4. **Câu 163 và Câu 171 (Part 7):** Là 2 câu chèn câu vào vị trí `[1]`, `[2]`, `[3]`, `[4]` nên đã gán `[2380601873_SHUFFLE_A] 0` theo đúng ràng buộc đề bài.

---

## 5. Bảng đối chiếu nhanh đáp án 100 câu (`Reading v03.pdf`)

- **Part 5 (101–130):**
  - 101–110: `101.B` `102.A` `103.A` `104.C` `105.D` `106.C` `107.A` `108.C` `109.B` `110.A`
  - 111–120: `111.B` `112.A` `113.A` `114.D` `115.C` `116.D` `117.C` `118.D` `119.D` `120.C`
  - 121–130: `121.D` `122.C` `123.A` `124.B` `125.B` `126.D` `127.D` `128.B` `129.D` `130.A`
- **Part 6 (131–146):**
  - 131–134: `131.C` `132.A` `133.B` `134.D`
  - 135–138: `135.A` `136.D` `137.D` `138.A`
  - 139–142: `139.D` `140.B` `141.D` `142.A`
  - 143–146: `143.A` `144.C` `145.B` `146.C`
- **Part 7 (147–200):**
  - 147–160: `147.C` `148.B` `149.C` `150.B` `151.B` `152.C` `153.A` `154.B` `155.B` `156.A` `157.D` `158.A` `159.D` `160.B`
  - 161–175: `161.C` `162.D` `163.B` `164.C` `165.B` `166.D` `167.B` `168.C` `169.A` `170.B` `171.D` `172.B` `173.A` `174.A` `175.C`
  - 176–190: `176.D` `177.B` `178.B` `179.D` `180.A` `181.B` `182.C` `183.D` `184.A` `185.A` `186.B` `187.D` `188.A` `189.D` `190.C`
  - 191–200: `191.B` `192.D` `193.C` `194.B` `195.A` `196.A` `197.D` `198.B` `199.C` `200.B`

