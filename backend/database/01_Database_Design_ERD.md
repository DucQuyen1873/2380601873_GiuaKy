# Phân tích và Thiết kế Cơ sở dữ liệu — Hệ thống thi TOEIC Reading

- **Hệ quản trị CSDL:** Microsoft SQL Server
- **Tên CSDL:** `TOEICDb`
- **Tích hợp nền tảng:** Kế thừa hệ thống tài khoản & phân quyền chuẩn của **ASP.NET Boilerplate (ABP 10.2.0)** (`AbpUsers`, `AbpRoles`, `AbpUserRoles`), mở rộng 11 bảng nghiệp vụ cho hệ thống thi TOEIC Reading (Part 5, 6, 7).
- **Mã sinh viên thực hiện:** `2380601873`

---

## 1. Phân tích yêu cầu lưu trữ

Hệ thống phải đáp ứng đầy đủ các đặc thù của đề thi TOEIC Reading (100 câu, 75 phút) và quy trình quản lý – dự thi:

1. **Tài khoản và phân quyền chặt chẽ (`AbpUsers`, `AbpRoles`, `AbpUserRoles`):**
   - Phân tách rõ vai trò **`Admin` / `Teacher`** (đăng nhập Website quản trị) và **`Student`** (đăng nhập App di động bằng `MSSV` tối thiểu 10 chữ số + mật khẩu).
   - Bổ sung cột `StudentCode` trên `AbpUsers` (chỉ mục duy nhất khi khác `NULL`) để quản lý MSSV chuẩn.
2. **Cấu trúc phân cấp 2 mức của đề thi TOEIC Reading:**
   - **Mức 1 – Part 5 (Câu hỏi độc lập, 101–130):** `[Exams] -> [ExamParts] -> [Questions] -> [QuestionOptions]` (`QuestionGroupId = NULL`).
   - **Mức 2 – Part 6 (131–146) & Part 7 (147–200) (Câu hỏi nhóm theo bài đọc/hình ảnh):** `[Exams] -> [ExamParts] -> [QuestionGroups] -> [Passages] -> [PassageImages]` và `[QuestionGroups] -> [Questions] -> [QuestionOptions]`.
   - Hỗ trợ đầy đủ bài đọc đơn (1 passage), bài đọc đôi (2 passages), bài đọc ba (3 passages) kèm nhiều hình ảnh/bảng.
3. **Hoán vị cố định khi xuất bản & ánh xạ về câu gốc:**
   - Khi giảng viên bấm **Xuất bản (Publish)**, hệ thống trộn ngẫu nhiên theo đúng cờ `AllowShuffleQuestion` (`SHUFFLE_Q`) và `AllowShuffleAnswers` (`SHUFFLE_A`), lưu cố định vào **`PublishedExamQuestions`** và **`PublishedQuestionOptions`**.
   - Đáp án đúng (`IsCorrect`) đi theo **nội dung đáp án gốc (`OriginalOptionId`)**, không phụ thuộc chữ cái A/B/C/D cũ.
   - Bảng gốc (`Questions`, `QuestionOptions`) luôn giữ nguyên vẹn để chấm điểm và thống kê **Top 10 câu sai nhiều nhất theo câu gốc**.
4. **Quản lý lượt làm bài, thời gian máy chủ & bảo vệ dữ liệu:**
   - `ExamAttempts` lưu `StartedAtUtc` và `ExpiresAtUtc = StartedAtUtc + DurationMinutes` theo giờ máy chủ → thoát app vào lại vẫn đếm ngược tiếp, không reset giờ.
   - `ExamAttemptAnswers` tách rõ **câu làm đúng** (`IsCorrect = 1`), **câu làm sai** (`SelectedPublishedOptionId IS NOT NULL AND IsCorrect = 0`) và **câu bỏ qua** (`SelectedPublishedOptionId IS NULL`).
   - Ràng buộc `FK_ExamAttempts_Exams` dùng `ON DELETE NO ACTION` + kiểm tra nghiệp vụ để đảm bảo **đề đã có lượt thi thì không được sửa hoặc xóa**.
5. **Nguyên tắc Import file `.docx` không lưu rác vào CSDL:**
   - Khi file `.docx` còn lỗi định dạng, **tuyệt đối không ghi bất kỳ bản ghi nào vào SQL Server**. Dữ liệu đang chỉnh sửa lỗi được lưu tạm trong bộ nhớ máy chủ (`IMemoryCache`) + thư mục tạm theo `draftToken`; chỉ khi kiểm tra đạt 0 lỗi mới ghi toàn bộ vào CSDL trong **1 Database Transaction**.

---

## 2. Sơ đồ quan hệ thực thể (ERD)

```mermaid
erDiagram
    AbpUsers ||--o{ AbpUserRoles : "co"
    AbpRoles ||--o{ AbpUserRoles : "gan cho"
    AbpUsers ||--o{ Exams : "tao / xuat ban"
    AbpUsers ||--o{ ExamAttempts : "thuc hien"

    Exams ||--|{ ExamParts : "gom 3 part (5,6,7)"
    Exams ||--o{ Questions : "chua 100 cau goc"
    Exams ||--o{ PublishedExamQuestions : "ban tron co dinh"
    Exams ||--o{ ExamAttempts : "co luot thi"

    ExamParts ||--o{ QuestionGroups : "chua nhom (Part 6,7)"
    ExamParts ||--|{ Questions : "chua cau hoi"

    QuestionGroups ||--|{ Passages : "co 1..3 bai doc"
    QuestionGroups ||--o{ Questions : "nhom cau phu thuoc"

    Passages ||--o{ PassageImages : "co hinh anh"

    Questions ||--|{ QuestionOptions : "co 4 dap an goc"
    Questions ||--o{ PublishedExamQuestions : "anh xa cau goc"
    Questions ||--o{ ExamAttemptAnswers : "thong ke theo cau goc"

    PublishedExamQuestions ||--|{ PublishedQuestionOptions : "4 dap an da tron"
    PublishedExamQuestions ||--o{ ExamAttemptAnswers : "cau tra loi SV"

    QuestionOptions ||--o{ PublishedQuestionOptions : "anh xa dap an goc"
    QuestionOptions ||--o{ ExamAttemptAnswers : "dap an goc da chon"
    PublishedQuestionOptions ||--o{ ExamAttemptAnswers : "dap an tron da chon"

    ExamAttempts ||--o{ ExamAttemptAnswers : "chi tiet bai lam"

    AbpUsers {
        bigint Id PK
        nvarchar UserName UK
        nvarchar StudentCode UK
        nvarchar Password
        nvarchar Name
        nvarchar Surname
        nvarchar EmailAddress
        bit IsActive
    }

    AbpRoles {
        int Id PK
        nvarchar Name UK
        nvarchar DisplayName
    }

    AbpUserRoles {
        bigint Id PK
        bigint UserId FK
        int RoleId FK
    }

    Exams {
        int Id PK
        nvarchar Title
        nvarchar Description
        int DurationMinutes
        int TotalQuestions
        tinyint Status
        nvarchar SourceFileName
        datetime2 PublishedAtUtc
        bigint PublishedByUserId FK
        bigint CreatorUserId FK
        datetime2 CreationTime
        bit IsDeleted
    }

    ExamParts {
        int Id PK
        int ExamId FK
        tinyint PartNumber
        nvarchar Title
        nvarchar Directions
        int DisplayOrder
    }

    QuestionGroups {
        int Id PK
        int ExamPartId FK
        nvarchar GroupCode
        nvarchar Instruction
        int GroupOrder
    }

    Passages {
        int Id PK
        int QuestionGroupId FK
        int PassageOrder
        nvarchar PassageType
        nvarchar Title
        nvarchar ContentHtml
        nvarchar ContentPlainText
    }

    PassageImages {
        int Id PK
        int PassageId FK
        nvarchar ImageUrl
        nvarchar Caption
        int DisplayOrder
        int Width
        int Height
    }

    Questions {
        int Id PK
        int ExamId FK
        int ExamPartId FK
        int QuestionGroupId FK
        int QuestionNumber
        nvarchar Content
        nvarchar Hint
        bit AllowShuffleQuestion
        bit AllowShuffleAnswers
        char ContentHash
    }

    QuestionOptions {
        int Id PK
        int QuestionId FK
        char OptionLabel
        nvarchar Content
        bit IsCorrect
    }

    PublishedExamQuestions {
        int Id PK
        int ExamId FK
        int OriginalQuestionId FK
        int DisplayQuestionNumber
        int DisplayOrder
    }

    PublishedQuestionOptions {
        int Id PK
        int PublishedExamQuestionId FK
        int OriginalOptionId FK
        char DisplayLabel
        bit IsCorrect
    }

    ExamAttempts {
        bigint Id PK
        int ExamId FK
        bigint StudentUserId FK
        datetime2 StartedAtUtc
        datetime2 ExpiresAtUtc
        datetime2 SubmittedAtUtc
        tinyint Status
        int TotalQuestions
        int CorrectCount
        int WrongCount
        int SkippedCount
        decimal Score
    }

    ExamAttemptAnswers {
        bigint Id PK
        bigint ExamAttemptId FK
        int PublishedExamQuestionId FK
        int OriginalQuestionId FK
        int SelectedPublishedOptionId FK
        int SelectedOriginalOptionId FK
        bit IsCorrect
        datetime2 UpdatedAtUtc
    }
```

---

## 3. Mô tả chi tiết các bảng, khóa và ràng buộc

### 3.1. Nhóm Tài khoản & Phân quyền (ABP Identity mở rộng)

#### Bảng `AbpUsers` (có sẵn trong ABP, bổ sung cột `StudentCode`)
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `BIGINT` | `PK, IDENTITY` | Khóa chính người dùng |
| `UserName` | `NVARCHAR(256)` | `NOT NULL, UNIQUE` | Tên đăng nhập (với SV chính là MSSV) |
| `StudentCode` | `NVARCHAR(32)` | `NULL, UNIQUE (filtered)` | Mã số sinh viên (tối thiểu 10 chữ số, chỉ có ở SV) |
| `Password` | `NVARCHAR(128)` | `NOT NULL` | Mật khẩu đã băm (PasswordHasher) |
| `Name`, `Surname` | `NVARCHAR(64)` | `NOT NULL` | Họ và tên |
| `EmailAddress` | `NVARCHAR(256)` | `NOT NULL` | Email |
| `IsActive`, `IsDeleted` | `BIT` | `NOT NULL` | Trạng thái hoạt động & xóa mềm ABP |

- **Vai trò chuẩn trong `AbpRoles`:** `Admin`, `Teacher` (Giảng viên), `Student` (Sinh viên).
- **Quy tắc phân quyền đăng nhập:**
  - Website Giảng viên chỉ chấp nhận user thuộc role `Teacher` hoặc `Admin`; tài khoản `Student` sẽ bị từ chối.
  - App Sinh viên chỉ chấp nhận user thuộc role `Student` (đăng nhập bằng `MSSV` + mật khẩu); tài khoản `Teacher`/`Admin` sẽ bị từ chối.

---

### 3.2. Nhóm Cấu trúc Đề thi gốc (Chưa trộn)

#### Bảng `Exams` — Thông tin đề thi
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã đề thi |
| `Title` | `NVARCHAR(256)` | `NOT NULL` | Tên đề (từ thẻ `[2380601873_EXAM]`) |
| `Description` | `NVARCHAR(1000)` | `NULL` | Mô tả thêm |
| `DurationMinutes` | `INT` | `NOT NULL, DEFAULT 75, CHECK (> 0)` | Thời gian làm bài (phút, từ `[2380601873_TIME]`) |
| `TotalQuestions` | `INT` | `NOT NULL, DEFAULT 100, CHECK (> 0)` | Tổng số câu hỏi |
| `Status` | `TINYINT` | `NOT NULL, DEFAULT 0, CHECK (IN (0,1,2))` | `0`: Draft (Nháp), `1`: Published (Đã xuất bản), `2`: Closed (Đóng ca thi) |
| `SourceFileName` | `NVARCHAR(260)` | `NULL` | Tên file `.docx` gốc |
| `PublishedAtUtc` | `DATETIME2` | `NULL` | Thời điểm xuất bản |
| `PublishedByUserId` | `BIGINT` | `NULL, FK -> AbpUsers(Id)` | Giảng viên xuất bản |
| `CreatorUserId`, `CreationTime`, `LastModifierUserId`, `LastModificationTime`, `IsDeleted`, `DeleterUserId`, `DeletionTime` | Chuẩn `FullAuditedEntity` ABP | `NOT NULL` (với `CreationTime`, `IsDeleted`) | Theo dõi lịch sử tạo/sửa/xóa mềm |

#### Bảng `ExamParts` — Các phần thi (Part 5, 6, 7)
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã Part |
| `ExamId` | `INT` | `NOT NULL, FK -> Exams(Id) ON DELETE CASCADE` | Thuộc đề thi |
| `PartNumber` | `TINYINT` | `NOT NULL, CHECK (IN (5, 6, 7))` | Số hiệu Part |
| `Title` | `NVARCHAR(100)` | `NOT NULL` | Tên hiển thị (VD: `Part 5`) |
| `Directions` | `NVARCHAR(MAX)` | `NULL` | Hướng dẫn làm bài |
| `DisplayOrder` | `INT` | `NOT NULL` | Thứ tự hiển thị (1, 2, 3) |
| **Unique** | `UQ_ExamParts_Exam_Part` | `UNIQUE (ExamId, PartNumber)` | Mỗi đề chỉ có 1 Part 5, 1 Part 6, 1 Part 7 |

#### Bảng `QuestionGroups` — Nhóm câu hỏi dùng chung bài đọc (Part 6 & 7)
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã nhóm câu |
| `ExamPartId` | `INT` | `NOT NULL, FK -> ExamParts(Id) ON DELETE CASCADE` | Thuộc Part 6 hoặc Part 7 |
| `GroupCode` | `NVARCHAR(50)` | `NOT NULL` | Mã nhóm (VD: `131-134`, `186-190`) |
| `Instruction` | `NVARCHAR(500)` | `NULL` | Dòng dẫn (VD: `Questions 131-134 refer to the following article.`) |
| `GroupOrder` | `INT` | `NOT NULL` | Thứ tự nhóm cố định trong Part |
| **Unique** | `UQ_QuestionGroups_Part_Order` | `UNIQUE (ExamPartId, GroupOrder)` | Giữ thứ tự nhóm ổn định |

#### Bảng `Passages` — Bài đọc thuộc nhóm câu (1 đến 3 đoạn)
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã bài đọc |
| `QuestionGroupId` | `INT` | `NOT NULL, FK -> QuestionGroups(Id) ON DELETE CASCADE` | Thuộc nhóm câu |
| `PassageOrder` | `INT` | `NOT NULL, CHECK (BETWEEN 1 AND 5)` | Thứ tự đoạn trong nhóm (1: đơn, 2: đôi, 3: ba) |
| `PassageType` | `NVARCHAR(50)` | `NULL` | Loại văn bản (`Article`, `Email`, `Form`, `Invoice`, `Survey`, `TextMessage`...) |
| `Title` | `NVARCHAR(256)` | `NULL` | Tiêu đề bài đọc (nếu có) |
| `ContentHtml` | `NVARCHAR(MAX)` | `NULL` | Nội dung bài đọc định dạng HTML sạch (văn bản, bảng, chỗ trống) |
| `ContentPlainText` | `NVARCHAR(MAX)` | `NULL` | Văn bản thuần (phục vụ kiểm tra trùng câu Part 6 & tìm kiếm) |
| **Unique** | `UQ_Passages_Group_Order` | `UNIQUE (QuestionGroupId, PassageOrder)` | Không trùng thứ tự đoạn trong nhóm |

#### Bảng `PassageImages` — Hình ảnh đính kèm bài đọc
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã hình ảnh |
| `PassageId` | `INT` | `NOT NULL, FK -> Passages(Id) ON DELETE CASCADE` | Thuộc bài đọc |
| `ImageUrl` | `NVARCHAR(500)` | `NOT NULL` | Đường dẫn ảnh tĩnh (VD: `/uploads/exams/1/p7_147_form.png`) |
| `Caption` | `NVARCHAR(256)` | `NULL` | Chú thích ảnh |
| `DisplayOrder` | `INT` | `NOT NULL, DEFAULT 1` | Thứ tự hiển thị ảnh |
| `Width`, `Height` | `INT` | `NULL` | Kích thước gốc (hỗ trợ tối ưu hiển thị/zoom trên mobile) |

#### Bảng `Questions` — Câu hỏi gốc
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã câu hỏi gốc |
| `ExamId` | `INT` | `NOT NULL, FK -> Exams(Id) ON DELETE NO ACTION` | Thuộc đề thi (tránh multiple cascade paths) |
| `ExamPartId` | `INT` | `NOT NULL, FK -> ExamParts(Id) ON DELETE CASCADE` | Thuộc Part |
| `QuestionGroupId` | `INT` | `NULL, FK -> QuestionGroups(Id) ON DELETE NO ACTION` | `NULL` với Part 5; `NOT NULL` với Part 6 & 7 |
| `QuestionNumber` | `INT` | `NOT NULL, CHECK (BETWEEN 101 AND 200)` | Số câu gốc (101–200) |
| `Content` | `NVARCHAR(MAX)` | `NULL` | Nội dung câu hỏi (Part 6 có thể để trống/chỉ số chỗ trống) |
| `Hint` | `NVARCHAR(MAX)` | `NULL` | Gợi ý/giải thích (từ `[2380601873_HINT]`, viết theo nội dung đáp án) |
| `AllowShuffleQuestion` | `BIT` | `NOT NULL, DEFAULT 0` | Cờ hoán vị câu hỏi (`[2380601873_SHUFFLE_Q]`) |
| `AllowShuffleAnswers` | `BIT` | `NOT NULL, DEFAULT 1` | Cờ hoán vị đáp án (`[2380601873_SHUFFLE_A]`) |
| `ContentHash` | `CHAR(64)` | `NULL` | Mã băm SHA-256 chuẩn hóa dùng kiểm tra trùng lặp |
| **Unique** | `UQ_Questions_Exam_Number` | `UNIQUE (ExamId, QuestionNumber)` | Không trùng số thứ tự câu trong cùng 1 đề |

#### Bảng `QuestionOptions` — 4 đáp án gốc của câu hỏi
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã đáp án gốc |
| `QuestionId` | `INT` | `NOT NULL, FK -> Questions(Id) ON DELETE CASCADE` | Thuộc câu hỏi gốc |
| `OptionLabel` | `CHAR(1)` | `NOT NULL, CHECK (IN ('A','B','C','D'))` | Nhãn gốc A, B, C, D |
| `Content` | `NVARCHAR(1000)` | `NOT NULL` | Nội dung đáp án |
| `IsCorrect` | `BIT` | `NOT NULL, DEFAULT 0` | `1` nếu là đáp án đúng (gắn với nội dung) |
| **Unique** | `UQ_QuestionOptions_Question_Label` | `UNIQUE (QuestionId, OptionLabel)` | Mỗi câu đủ và không trùng nhãn A, B, C, D |
| **Filtered Unique** | `UX_QuestionOptions_OneCorrectPerQuestion` | `UNIQUE (QuestionId) WHERE IsCorrect = 1` | Đảm bảo mỗi câu có đúng 1 đáp án đúng |

---

### 3.3. Nhóm Bản đề đã trộn cố định khi Xuất bản

#### Bảng `PublishedExamQuestions` — Ánh xạ vị trí câu sau khi trộn
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã câu trong bản đã trộn |
| `ExamId` | `INT` | `NOT NULL, FK -> Exams(Id) ON DELETE CASCADE` | Thuộc đề thi đã xuất bản |
| `OriginalQuestionId` | `INT` | `NOT NULL, FK -> Questions(Id) ON DELETE NO ACTION` | Ánh xạ về câu hỏi gốc |
| `DisplayQuestionNumber` | `INT` | `NOT NULL, CHECK (BETWEEN 101 AND 200)` | Số câu hiển thị cho sinh viên (VD: gốc 101 → hiển thị 105) |
| `DisplayOrder` | `INT` | `NOT NULL, CHECK (BETWEEN 1 AND 100)` | Thứ tự hiển thị 1..100 |
| **Unique** | `UQ_PublishedQ_Exam_DisplayNum` | `UNIQUE (ExamId, DisplayQuestionNumber)` | Không trùng số câu hiển thị |
| **Unique** | `UQ_PublishedQ_Exam_OriginalQ` | `UNIQUE (ExamId, OriginalQuestionId)` | Mỗi câu gốc xuất hiện đúng 1 lần |

#### Bảng `PublishedQuestionOptions` — Ánh xạ thứ tự A/B/C/D sau khi trộn
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | `PK, IDENTITY` | Mã đáp án trong bản đã trộn |
| `PublishedExamQuestionId` | `INT` | `NOT NULL, FK -> PublishedExamQuestions(Id) ON DELETE CASCADE` | Thuộc câu đã trộn |
| `OriginalOptionId` | `INT` | `NOT NULL, FK -> QuestionOptions(Id) ON DELETE NO ACTION` | Ánh xạ về đáp án gốc (để lấy nội dung) |
| `DisplayLabel` | `CHAR(1)` | `NOT NULL, CHECK (IN ('A','B','C','D'))` | Chữ cái hiển thị sau khi trộn (VD: gốc A → hiển thị C) |
| `IsCorrect` | `BIT` | `NOT NULL` | Đáp án đúng đi theo nội dung gốc |
| **Unique** | `UQ_PublishedOpt_Q_Label` | `UNIQUE (PublishedExamQuestionId, DisplayLabel)` | Không trùng A/B/C/D sau trộn |
| **Unique** | `UQ_PublishedOpt_Q_OriginalOpt` | `UNIQUE (PublishedExamQuestionId, OriginalOptionId)` | Mỗi đáp án gốc xuất hiện đúng 1 lần |
| **Filtered Unique** | `UX_PublishedOpt_OneCorrectPerQ` | `UNIQUE (PublishedExamQuestionId) WHERE IsCorrect = 1` | Đảm bảo sau trộn vẫn chỉ có 1 đáp án đúng |

---

### 3.4. Nhóm Lượt làm bài & Kết quả

#### Bảng `ExamAttempts` — Lượt làm bài của sinh viên
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `BIGINT` | `PK, IDENTITY` | Mã lượt thi |
| `ExamId` | `INT` | `NOT NULL, FK -> Exams(Id) ON DELETE NO ACTION` | Đề thi (`NO ACTION` bảo vệ đề đã có lượt thi) |
| `StudentUserId` | `BIGINT` | `NOT NULL, FK -> AbpUsers(Id) ON DELETE NO ACTION` | Sinh viên làm bài |
| `StartedAtUtc` | `DATETIME2` | `NOT NULL` | Giờ bắt đầu theo máy chủ (UTC) |
| `ExpiresAtUtc` | `DATETIME2` | `NOT NULL` | Giờ hết hạn theo máy chủ (`StartedAtUtc + DurationMinutes`) |
| `SubmittedAtUtc` | `DATETIME2` | `NULL` | Giờ nộp bài thực tế |
| `Status` | `TINYINT` | `NOT NULL, DEFAULT 0, CHECK (IN (0,1,2))` | `0`: InProgress, `1`: Submitted, `2`: AutoSubmitted (hết giờ) |
| `TotalQuestions` | `INT` | `NOT NULL, DEFAULT 100` | Tổng số câu của đề |
| `CorrectCount` | `INT` | `NOT NULL, DEFAULT 0` | Tổng số câu đúng |
| `WrongCount` | `INT` | `NOT NULL, DEFAULT 0` | Tổng số câu làm sai (đã chọn nhưng sai) |
| `SkippedCount` | `INT` | `NOT NULL, DEFAULT 0` | Tổng số câu bỏ qua (không chọn) |
| `Score` | `DECIMAL(5,2)` | `NOT NULL, DEFAULT 0` | Điểm số (hệ 100 = số câu đúng; không quy đổi sang thang 495 TOEIC) |
| **Check** | `CK_ExamAttempts_Time` | `ExpiresAtUtc > StartedAtUtc` | Thời gian hợp lệ |
| **Index** | `IX_ExamAttempts_Exam_Student_Status` | `(ExamId, StudentUserId, Status)` | Tìm nhanh lượt đang làm dở khi SV thoát app vào lại |

#### Bảng `ExamAttemptAnswers` — Chi tiết câu trả lời của sinh viên
| Cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
| :--- | :--- | :--- | :--- |
| `Id` | `BIGINT` | `PK, IDENTITY` | Mã dòng trả lời |
| `ExamAttemptId` | `BIGINT` | `NOT NULL, FK -> ExamAttempts(Id) ON DELETE CASCADE` | Thuộc lượt làm bài |
| `PublishedExamQuestionId` | `INT` | `NOT NULL, FK -> PublishedExamQuestions(Id) ON DELETE NO ACTION` | Câu hiển thị trong bản trộn |
| `OriginalQuestionId` | `INT` | `NOT NULL, FK -> Questions(Id) ON DELETE NO ACTION` | Ánh xạ trực tiếp câu gốc để thống kê Top 10 |
| `SelectedPublishedOptionId` | `INT` | `NULL, FK -> PublishedQuestionOptions(Id) ON DELETE NO ACTION` | Đáp án đã chọn (`NULL` nếu hủy chọn / bỏ qua) |
| `SelectedOriginalOptionId` | `INT` | `NULL, FK -> QuestionOptions(Id) ON DELETE NO ACTION` | Đáp án gốc tương ứng |
| `IsCorrect` | `BIT` | `NULL` | `1`: Đúng, `0`: Sai, `NULL`: Bỏ qua hoặc chưa nộp |
| `UpdatedAtUtc` | `DATETIME2` | `NOT NULL` | Thời điểm chọn/đổi đáp án gần nhất |
| **Unique** | `UQ_AttemptAnswers_Attempt_PublishedQ` | `UNIQUE (ExamAttemptId, PublishedExamQuestionId)` | Mỗi câu trong 1 lượt chỉ có 1 bản ghi trả lời |
| **Index** | `IX_AttemptAnswers_OriginalQ_Stats` | `(OriginalQuestionId, IsCorrect) INCLUDE (SelectedPublishedOptionId, ExamAttemptId)` | Tối ưu truy vấn thống kê Top 10 câu sai nhiều nhất |

---

## 4. Truy vấn thống kê chuẩn (Top 10 câu sai nhiều nhất theo câu gốc)

```sql
-- Thống kê theo từng đề: chỉ tính các lượt đã nộp (Status IN (1, 2))
-- Tách rõ số lượt làm sai (WrongCount) và số lượt bỏ qua (SkippedCount) theo câu gốc
SELECT TOP 10
    q.Id AS OriginalQuestionId,
    ep.PartNumber,
    q.QuestionNumber AS OriginalQuestionNumber,
    q.Content AS QuestionContent,
    COUNT(a.Id) AS TotalAttempts,
    SUM(CASE WHEN a.SelectedPublishedOptionId IS NOT NULL AND a.IsCorrect = 0 THEN 1 ELSE 0 END) AS WrongCount,
    SUM(CASE WHEN a.SelectedPublishedOptionId IS NULL THEN 1 ELSE 0 END) AS SkippedCount,
    CAST(
        100.0 * SUM(CASE WHEN a.SelectedPublishedOptionId IS NOT NULL AND a.IsCorrect = 0 THEN 1 ELSE 0 END)
        / NULLIF(COUNT(a.Id), 0)
        AS DECIMAL(5,2)
    ) AS WrongRatePercent
FROM dbo.ExamAttemptAnswers a
INNER JOIN dbo.ExamAttempts att ON att.Id = a.ExamAttemptId
INNER JOIN dbo.Questions q ON q.Id = a.OriginalQuestionId
INNER JOIN dbo.ExamParts ep ON ep.Id = q.ExamPartId
WHERE att.ExamId = @ExamId
  AND att.Status IN (1, 2)
GROUP BY q.Id, ep.PartNumber, q.QuestionNumber, q.Content
ORDER BY WrongCount DESC, WrongRatePercent DESC, q.QuestionNumber ASC;
```

---

## 5. Lưu ý thiết kế đặc thù SQL Server

- **Không xảy ra lỗi Multiple Cascade Paths:** Cây xóa tầng (`ON DELETE CASCADE`) đi duy nhất theo luồng `Exams -> ExamParts -> QuestionGroups -> Passages -> PassageImages`, `ExamParts -> Questions -> QuestionOptions`, `Exams -> PublishedExamQuestions -> PublishedQuestionOptions`, và `ExamAttempts -> ExamAttemptAnswers`. Tất cả liên kết tham chiếu chéo (`Questions.ExamId`, `Questions.QuestionGroupId`, `PublishedExamQuestions.OriginalQuestionId`, `ExamAttempts.ExamId`, `ExamAttemptAnswers.*`) đều dùng `ON DELETE NO ACTION`.
- **Đồng bộ với EF Core Migration ở Bước 5:** Ở Bước 5, toàn bộ bảng và ràng buộc trên sẽ được khai báo tương ứng bằng Entity + Fluent API trong `TOEIC.Core` và `TOEIC.EntityFrameworkCore` để EF Core Migration tạo chính xác cấu trúc này trên `TOEICDb`.
