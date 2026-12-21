/* ============================================================================
   SCRIPT TAO CO SO DU LIEU HE THONG THI TOEIC READING (MICROSOFT SQL SERVER)
   Sinh vien: 2380601873
   Ghi chu:
   - Script co the chay doc lap de kiem thu tren SQL Server / SSMS.
   - Khi tich hop voi ASP.NET Boilerplate (Buoc 5), bang AbpUsers/AbpRoles/
     AbpUserRoles da co san tu migration goc cua ABP, chi bo sung cot
     StudentCode va 11 bang nghiep vu ben duoi.
   ============================================================================ */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID(N'TOEICDb') IS NULL
BEGIN
    CREATE DATABASE [TOEICDb];
END
GO

USE [TOEICDb];
GO

/* ============================================================================
   1. BANG TAI KHOAN & PHAN QUYEN (ABP IDENTITY - TAO NEU CHUA TON TAI)
   ============================================================================ */

IF OBJECT_ID(N'dbo.AbpRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AbpRoles (
        Id                   INT IDENTITY(1,1) NOT NULL,
        Name                 NVARCHAR(32)      NOT NULL,
        DisplayName          NVARCHAR(64)      NOT NULL,
        NormalizedName       NVARCHAR(32)      NOT NULL,
        Description          NVARCHAR(500)     NULL,
        IsStatic             BIT               NOT NULL CONSTRAINT DF_AbpRoles_IsStatic DEFAULT (0),
        IsDefault            BIT               NOT NULL CONSTRAINT DF_AbpRoles_IsDefault DEFAULT (0),
        CreationTime         DATETIME2         NOT NULL CONSTRAINT DF_AbpRoles_CreationTime DEFAULT (SYSUTCDATETIME()),
        IsDeleted            BIT               NOT NULL CONSTRAINT DF_AbpRoles_IsDeleted DEFAULT (0),
        CONSTRAINT PK_AbpRoles PRIMARY KEY CLUSTERED (Id)
    );
    CREATE UNIQUE INDEX UX_AbpRoles_NormalizedName
        ON dbo.AbpRoles (NormalizedName) WHERE IsDeleted = 0;
END
GO

IF OBJECT_ID(N'dbo.AbpUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AbpUsers (
        Id                   BIGINT IDENTITY(1,1) NOT NULL,
        UserName             NVARCHAR(256)        NOT NULL,
        NormalizedUserName   NVARCHAR(256)        NOT NULL,
        StudentCode          NVARCHAR(32)         NULL,
        Password             NVARCHAR(128)        NOT NULL,
        Name                 NVARCHAR(64)         NOT NULL,
        Surname              NVARCHAR(64)         NOT NULL,
        EmailAddress         NVARCHAR(256)        NOT NULL,
        NormalizedEmailAddress NVARCHAR(256)      NOT NULL,
        IsActive             BIT                  NOT NULL CONSTRAINT DF_AbpUsers_IsActive DEFAULT (1),
        CreationTime         DATETIME2            NOT NULL CONSTRAINT DF_AbpUsers_CreationTime DEFAULT (SYSUTCDATETIME()),
        IsDeleted            BIT                  NOT NULL CONSTRAINT DF_AbpUsers_IsDeleted DEFAULT (0),
        CONSTRAINT PK_AbpUsers PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_AbpUsers_StudentCode_MinLen CHECK (StudentCode IS NULL OR LEN(StudentCode) >= 10)
    );
    CREATE UNIQUE INDEX UX_AbpUsers_NormalizedUserName
        ON dbo.AbpUsers (NormalizedUserName) WHERE IsDeleted = 0;
END
ELSE IF COL_LENGTH(N'dbo.AbpUsers', N'StudentCode') IS NULL
BEGIN
    ALTER TABLE dbo.AbpUsers ADD StudentCode NVARCHAR(32) NULL;
    ALTER TABLE dbo.AbpUsers
        ADD CONSTRAINT CK_AbpUsers_StudentCode_MinLen CHECK (StudentCode IS NULL OR LEN(StudentCode) >= 10);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AbpUsers_StudentCode' AND object_id = OBJECT_ID(N'dbo.AbpUsers'))
BEGIN
    CREATE UNIQUE INDEX UX_AbpUsers_StudentCode
        ON dbo.AbpUsers (StudentCode)
        WHERE StudentCode IS NOT NULL AND IsDeleted = 0;
END
GO

IF OBJECT_ID(N'dbo.AbpUserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AbpUserRoles (
        Id           BIGINT IDENTITY(1,1) NOT NULL,
        UserId       BIGINT               NOT NULL,
        RoleId       INT                  NOT NULL,
        CreationTime DATETIME2            NOT NULL CONSTRAINT DF_AbpUserRoles_CreationTime DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_AbpUserRoles PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_AbpUserRoles_Users FOREIGN KEY (UserId) REFERENCES dbo.AbpUsers(Id) ON DELETE CASCADE,
        CONSTRAINT FK_AbpUserRoles_Roles FOREIGN KEY (RoleId) REFERENCES dbo.AbpRoles(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_AbpUserRoles_User_Role UNIQUE (UserId, RoleId)
    );
END
GO

/* ============================================================================
   2. CAU TRUC DE THI GOC (EXAMS -> PARTS -> GROUPS -> PASSAGES -> IMAGES)
   ============================================================================ */

IF OBJECT_ID(N'dbo.Exams', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Exams (
        Id                    INT IDENTITY(1,1) NOT NULL,
        Title                 NVARCHAR(256)     NOT NULL,
        Description           NVARCHAR(1000)    NULL,
        DurationMinutes       INT               NOT NULL CONSTRAINT DF_Exams_DurationMinutes DEFAULT (75),
        TotalQuestions        INT               NOT NULL CONSTRAINT DF_Exams_TotalQuestions DEFAULT (100),
        Status                TINYINT           NOT NULL CONSTRAINT DF_Exams_Status DEFAULT (0), -- 0: Draft, 1: Published, 2: Closed
        SourceFileName        NVARCHAR(260)     NULL,
        PublishedAtUtc        DATETIME2         NULL,
        PublishedByUserId     BIGINT            NULL,
        CreatorUserId         BIGINT            NULL,
        CreationTime          DATETIME2         NOT NULL CONSTRAINT DF_Exams_CreationTime DEFAULT (SYSUTCDATETIME()),
        LastModifierUserId    BIGINT            NULL,
        LastModificationTime  DATETIME2         NULL,
        IsDeleted             BIT               NOT NULL CONSTRAINT DF_Exams_IsDeleted DEFAULT (0),
        DeleterUserId         BIGINT            NULL,
        DeletionTime          DATETIME2         NULL,
        CONSTRAINT PK_Exams PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_Exams_DurationMinutes CHECK (DurationMinutes > 0),
        CONSTRAINT CK_Exams_TotalQuestions  CHECK (TotalQuestions > 0),
        CONSTRAINT CK_Exams_Status          CHECK (Status IN (0, 1, 2)),
        CONSTRAINT FK_Exams_PublishedByUser FOREIGN KEY (PublishedByUserId) REFERENCES dbo.AbpUsers(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_Exams_CreatorUser     FOREIGN KEY (CreatorUserId)     REFERENCES dbo.AbpUsers(Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_Exams_Status_IsDeleted ON dbo.Exams (Status, IsDeleted);
END
GO

IF OBJECT_ID(N'dbo.ExamParts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExamParts (
        Id           INT IDENTITY(1,1) NOT NULL,
        ExamId       INT               NOT NULL,
        PartNumber   TINYINT           NOT NULL, -- 5, 6, 7
        Title        NVARCHAR(100)     NOT NULL,
        Directions   NVARCHAR(MAX)     NULL,
        DisplayOrder INT               NOT NULL,
        CONSTRAINT PK_ExamParts PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_ExamParts_PartNumber CHECK (PartNumber IN (5, 6, 7)),
        CONSTRAINT UQ_ExamParts_Exam_Part  UNIQUE (ExamId, PartNumber),
        CONSTRAINT FK_ExamParts_Exams      FOREIGN KEY (ExamId) REFERENCES dbo.Exams(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.QuestionGroups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QuestionGroups (
        Id          INT IDENTITY(1,1) NOT NULL,
        ExamPartId  INT               NOT NULL,
        GroupCode   NVARCHAR(50)      NOT NULL, -- VD: '131-134', '186-190'
        Instruction NVARCHAR(500)     NULL,
        GroupOrder  INT               NOT NULL,
        CONSTRAINT PK_QuestionGroups PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_QuestionGroups_Part_Order UNIQUE (ExamPartId, GroupOrder),
        CONSTRAINT FK_QuestionGroups_ExamParts  FOREIGN KEY (ExamPartId) REFERENCES dbo.ExamParts(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.Passages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Passages (
        Id               INT IDENTITY(1,1) NOT NULL,
        QuestionGroupId  INT               NOT NULL,
        PassageOrder     INT               NOT NULL, -- 1, 2, 3
        PassageType      NVARCHAR(50)      NULL,     -- Article, Email, Form, Invoice, Survey, TextMessage...
        Title            NVARCHAR(256)     NULL,
        ContentHtml      NVARCHAR(MAX)     NULL,
        ContentPlainText NVARCHAR(MAX)     NULL,
        CONSTRAINT PK_Passages PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_Passages_Order       CHECK (PassageOrder BETWEEN 1 AND 5),
        CONSTRAINT UQ_Passages_Group_Order UNIQUE (QuestionGroupId, PassageOrder),
        CONSTRAINT FK_Passages_Groups      FOREIGN KEY (QuestionGroupId) REFERENCES dbo.QuestionGroups(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.PassageImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PassageImages (
        Id           INT IDENTITY(1,1) NOT NULL,
        PassageId    INT               NOT NULL,
        ImageUrl     NVARCHAR(500)     NOT NULL,
        Caption      NVARCHAR(256)     NULL,
        DisplayOrder INT               NOT NULL CONSTRAINT DF_PassageImages_DisplayOrder DEFAULT (1),
        Width        INT               NULL,
        Height       INT               NULL,
        CONSTRAINT PK_PassageImages PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT FK_PassageImages_Passages FOREIGN KEY (PassageId) REFERENCES dbo.Passages(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_PassageImages_Passage_Order ON dbo.PassageImages (PassageId, DisplayOrder);
END
GO

/* ============================================================================
   3. CAU HOI GOC & DAP AN GOC
   ============================================================================ */

IF OBJECT_ID(N'dbo.Questions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Questions (
        Id                   INT IDENTITY(1,1) NOT NULL,
        ExamId               INT               NOT NULL,
        ExamPartId           INT               NOT NULL,
        QuestionGroupId      INT               NULL, -- NULL cho Part 5; NOT NULL cho Part 6 & 7
        QuestionNumber       INT               NOT NULL,
        Content              NVARCHAR(MAX)     NULL, -- Part 6 co the rong (chi so thu tu cho trong)
        Hint                 NVARCHAR(MAX)     NULL,
        AllowShuffleQuestion BIT               NOT NULL CONSTRAINT DF_Questions_AllowShuffleQ DEFAULT (0),
        AllowShuffleAnswers  BIT               NOT NULL CONSTRAINT DF_Questions_AllowShuffleA DEFAULT (1),
        ContentHash          CHAR(64)          NULL,
        CONSTRAINT PK_Questions PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_Questions_Number       CHECK (QuestionNumber BETWEEN 101 AND 200),
        CONSTRAINT UQ_Questions_Exam_Number  UNIQUE (ExamId, QuestionNumber),
        CONSTRAINT FK_Questions_Exams        FOREIGN KEY (ExamId)          REFERENCES dbo.Exams(Id)          ON DELETE NO ACTION,
        CONSTRAINT FK_Questions_ExamParts    FOREIGN KEY (ExamPartId)      REFERENCES dbo.ExamParts(Id)      ON DELETE CASCADE,
        CONSTRAINT FK_Questions_Groups       FOREIGN KEY (QuestionGroupId) REFERENCES dbo.QuestionGroups(Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_Questions_ExamPart ON dbo.Questions (ExamPartId, QuestionNumber);
    CREATE INDEX IX_Questions_Group    ON dbo.Questions (QuestionGroupId) WHERE QuestionGroupId IS NOT NULL;
END
GO

IF OBJECT_ID(N'dbo.QuestionOptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QuestionOptions (
        Id          INT IDENTITY(1,1) NOT NULL,
        QuestionId  INT               NOT NULL,
        OptionLabel CHAR(1)           NOT NULL, -- A, B, C, D
        Content     NVARCHAR(1000)    NOT NULL,
        IsCorrect   BIT               NOT NULL CONSTRAINT DF_QuestionOptions_IsCorrect DEFAULT (0),
        CONSTRAINT PK_QuestionOptions PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_QuestionOptions_Label          CHECK (OptionLabel IN ('A', 'B', 'C', 'D')),
        CONSTRAINT UQ_QuestionOptions_Question_Label UNIQUE (QuestionId, OptionLabel),
        CONSTRAINT FK_QuestionOptions_Questions      FOREIGN KEY (QuestionId) REFERENCES dbo.Questions(Id) ON DELETE CASCADE
    );
    -- Moi cau hoi chi co duy nhat 1 dap an dung
    CREATE UNIQUE INDEX UX_QuestionOptions_OneCorrectPerQuestion
        ON dbo.QuestionOptions (QuestionId)
        WHERE IsCorrect = 1;
END
GO

/* ============================================================================
   4. BAN DE DA TRON CO DINH KHI XUAT BAN (ANH XA VE CAU & DAP AN GOC)
   ============================================================================ */

IF OBJECT_ID(N'dbo.PublishedExamQuestions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PublishedExamQuestions (
        Id                    INT IDENTITY(1,1) NOT NULL,
        ExamId                INT               NOT NULL,
        OriginalQuestionId    INT               NOT NULL,
        DisplayQuestionNumber INT               NOT NULL, -- So cau sau khi tron (101..200)
        DisplayOrder          INT               NOT NULL, -- Thu tu hien thi (1..100)
        CONSTRAINT PK_PublishedExamQuestions PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_PublishedQ_DisplayNum       CHECK (DisplayQuestionNumber BETWEEN 101 AND 200),
        CONSTRAINT CK_PublishedQ_DisplayOrder     CHECK (DisplayOrder BETWEEN 1 AND 100),
        CONSTRAINT UQ_PublishedQ_Exam_DisplayNum  UNIQUE (ExamId, DisplayQuestionNumber),
        CONSTRAINT UQ_PublishedQ_Exam_OriginalQ   UNIQUE (ExamId, OriginalQuestionId),
        CONSTRAINT FK_PublishedQ_Exams            FOREIGN KEY (ExamId)             REFERENCES dbo.Exams(Id)     ON DELETE CASCADE,
        CONSTRAINT FK_PublishedQ_OriginalQuestion FOREIGN KEY (OriginalQuestionId) REFERENCES dbo.Questions(Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_PublishedQ_Exam_Order ON dbo.PublishedExamQuestions (ExamId, DisplayOrder);
END
GO

IF OBJECT_ID(N'dbo.PublishedQuestionOptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PublishedQuestionOptions (
        Id                      INT IDENTITY(1,1) NOT NULL,
        PublishedExamQuestionId INT               NOT NULL,
        OriginalOptionId        INT               NOT NULL,
        DisplayLabel            CHAR(1)           NOT NULL, -- A, B, C, D sau khi tron
        IsCorrect               BIT               NOT NULL, -- Di theo noi dung dap an goc
        CONSTRAINT PK_PublishedQuestionOptions PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_PublishedOpt_Label          CHECK (DisplayLabel IN ('A', 'B', 'C', 'D')),
        CONSTRAINT UQ_PublishedOpt_Q_Label        UNIQUE (PublishedExamQuestionId, DisplayLabel),
        CONSTRAINT UQ_PublishedOpt_Q_OriginalOpt  UNIQUE (PublishedExamQuestionId, OriginalOptionId),
        CONSTRAINT FK_PublishedOpt_PublishedQ     FOREIGN KEY (PublishedExamQuestionId) REFERENCES dbo.PublishedExamQuestions(Id) ON DELETE CASCADE,
        CONSTRAINT FK_PublishedOpt_OriginalOption FOREIGN KEY (OriginalOptionId)        REFERENCES dbo.QuestionOptions(Id)        ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_PublishedOpt_OneCorrectPerQ
        ON dbo.PublishedQuestionOptions (PublishedExamQuestionId)
        WHERE IsCorrect = 1;
END
GO

/* ============================================================================
   5. LUOT LAM BAI & CAU TRA LOI CUA SINH VIEN
   ============================================================================ */

IF OBJECT_ID(N'dbo.ExamAttempts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExamAttempts (
        Id             BIGINT IDENTITY(1,1) NOT NULL,
        ExamId         INT                  NOT NULL,
        StudentUserId  BIGINT               NOT NULL,
        StartedAtUtc   DATETIME2            NOT NULL,
        ExpiresAtUtc   DATETIME2            NOT NULL,
        SubmittedAtUtc DATETIME2            NULL,
        Status         TINYINT              NOT NULL CONSTRAINT DF_ExamAttempts_Status DEFAULT (0), -- 0: InProgress, 1: Submitted, 2: AutoSubmitted
        TotalQuestions INT                  NOT NULL CONSTRAINT DF_ExamAttempts_TotalQ DEFAULT (100),
        CorrectCount   INT                  NOT NULL CONSTRAINT DF_ExamAttempts_Correct DEFAULT (0),
        WrongCount     INT                  NOT NULL CONSTRAINT DF_ExamAttempts_Wrong DEFAULT (0),
        SkippedCount   INT                  NOT NULL CONSTRAINT DF_ExamAttempts_Skipped DEFAULT (0),
        Score          DECIMAL(5,2)         NOT NULL CONSTRAINT DF_ExamAttempts_Score DEFAULT (0),
        CONSTRAINT PK_ExamAttempts PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT CK_ExamAttempts_Status  CHECK (Status IN (0, 1, 2)),
        CONSTRAINT CK_ExamAttempts_Time    CHECK (ExpiresAtUtc > StartedAtUtc),
        CONSTRAINT CK_ExamAttempts_Counts  CHECK (CorrectCount >= 0 AND WrongCount >= 0 AND SkippedCount >= 0),
        CONSTRAINT FK_ExamAttempts_Exams   FOREIGN KEY (ExamId)        REFERENCES dbo.Exams(Id)    ON DELETE NO ACTION,
        CONSTRAINT FK_ExamAttempts_Student FOREIGN KEY (StudentUserId) REFERENCES dbo.AbpUsers(Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_ExamAttempts_Exam_Student_Status ON dbo.ExamAttempts (ExamId, StudentUserId, Status);
    CREATE INDEX IX_ExamAttempts_Exam_Status         ON dbo.ExamAttempts (ExamId, Status) INCLUDE (Score, CorrectCount);
END
GO

IF OBJECT_ID(N'dbo.ExamAttemptAnswers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExamAttemptAnswers (
        Id                        BIGINT IDENTITY(1,1) NOT NULL,
        ExamAttemptId             BIGINT               NOT NULL,
        PublishedExamQuestionId   INT                  NOT NULL,
        OriginalQuestionId        INT                  NOT NULL,
        SelectedPublishedOptionId INT                  NULL, -- NULL = bo qua / huy chon
        SelectedOriginalOptionId  INT                  NULL,
        IsCorrect                 BIT                  NULL, -- 1: dung, 0: sai, NULL: bo qua / chua nop
        UpdatedAtUtc              DATETIME2            NOT NULL CONSTRAINT DF_ExamAttemptAnswers_UpdatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_ExamAttemptAnswers PRIMARY KEY CLUSTERED (Id),
        CONSTRAINT UQ_AttemptAnswers_Attempt_PublishedQ UNIQUE (ExamAttemptId, PublishedExamQuestionId),
        CONSTRAINT FK_AttemptAnswers_Attempt            FOREIGN KEY (ExamAttemptId)             REFERENCES dbo.ExamAttempts(Id)             ON DELETE CASCADE,
        CONSTRAINT FK_AttemptAnswers_PublishedQ         FOREIGN KEY (PublishedExamQuestionId)   REFERENCES dbo.PublishedExamQuestions(Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_AttemptAnswers_OriginalQ          FOREIGN KEY (OriginalQuestionId)        REFERENCES dbo.Questions(Id)                ON DELETE NO ACTION,
        CONSTRAINT FK_AttemptAnswers_SelectedPubOpt     FOREIGN KEY (SelectedPublishedOptionId) REFERENCES dbo.PublishedQuestionOptions(Id) ON DELETE NO ACTION,
        CONSTRAINT FK_AttemptAnswers_SelectedOrigOpt    FOREIGN KEY (SelectedOriginalOptionId)  REFERENCES dbo.QuestionOptions(Id)          ON DELETE NO ACTION
    );
    CREATE INDEX IX_AttemptAnswers_OriginalQ_Stats
        ON dbo.ExamAttemptAnswers (OriginalQuestionId, IsCorrect)
        INCLUDE (SelectedPublishedOptionId, ExamAttemptId);
END
GO

/* ============================================================================
   6. KIEM TRA NHANH DANH SACH BANG VUA TAO
   ============================================================================ */
SELECT
    t.name AS TableName,
    COUNT(c.column_id) AS ColumnCount
FROM sys.tables t
INNER JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.name IN (
    'AbpRoles', 'AbpUsers', 'AbpUserRoles',
    'Exams', 'ExamParts', 'QuestionGroups', 'Passages', 'PassageImages',
    'Questions', 'QuestionOptions',
    'PublishedExamQuestions', 'PublishedQuestionOptions',
    'ExamAttempts', 'ExamAttemptAnswers'
)
GROUP BY t.name
ORDER BY t.name;
GO
