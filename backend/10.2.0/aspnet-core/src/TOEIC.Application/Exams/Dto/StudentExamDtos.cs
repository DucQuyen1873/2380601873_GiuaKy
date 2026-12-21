using System;
using System.Collections.Generic;

namespace TOEIC.Exams.Dto;

public class StudentLoginInput
{
    public string StudentCode { get; set; }
    public string Password { get; set; }
}

public class StudentLoginResultDto
{
    public string AccessToken { get; set; }
    public int ExpireInSeconds { get; set; }
    public long UserId { get; set; }
    public string StudentCode { get; set; }
    public string FullName { get; set; }
}

public class StudentPublishedExamDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public long? ActiveAttemptId { get; set; }
    public int? RemainingSeconds { get; set; }
}

public class StudentExamPaperDto
{
    public long AttemptId { get; set; }
    public int ExamId { get; set; }
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime ServerUtcNow { get; set; }
    public int RemainingSeconds { get; set; }
    public bool IsLocked { get; set; }
    public AttemptStatus Status { get; set; }
    public List<StudentPartDto> Parts { get; set; } = new();
    /// <summary>Map: PublishedExamQuestionId -> SelectedPublishedOptionId</summary>
    public Dictionary<int, int> SavedAnswers { get; set; } = new();
}

public class StudentPartDto
{
    public byte PartNumber { get; set; }
    public string Title { get; set; }
    public List<StudentQuestionDto> StandaloneQuestions { get; set; } = new();
    public List<StudentGroupDto> Groups { get; set; } = new();
}

public class StudentGroupDto
{
    public int Id { get; set; }
    public string GroupCode { get; set; }
    public string Instruction { get; set; }
    public int GroupOrder { get; set; }
    public List<StudentPassageDto> Passages { get; set; } = new();
    public List<StudentQuestionDto> Questions { get; set; } = new();
}

public class StudentPassageDto
{
    public int Id { get; set; }
    public int PassageOrder { get; set; }
    public string PassageType { get; set; }
    public string ContentHtml { get; set; }
    public List<string> ImageUrls { get; set; } = new();
}

/// <summary>
/// Intentionally omits CorrectAnswer and Hint so they can NEVER leak to mobile during an active exam.
/// </summary>
public class StudentQuestionDto
{
    public int PublishedExamQuestionId { get; set; }
    public byte PartNumber { get; set; }
    public int DisplayQuestionNumber { get; set; }
    public int DisplayOrder { get; set; }
    public string Content { get; set; }
    public List<StudentOptionDto> Options { get; set; } = new();
}

/// <summary>
/// Intentionally omits IsCorrect so answers can NEVER leak during an active exam.
/// </summary>
public class StudentOptionDto
{
    public int PublishedQuestionOptionId { get; set; }
    public string DisplayLabel { get; set; }
    public string Content { get; set; }
}

public class StudentAnswerItemInput
{
    public int PublishedExamQuestionId { get; set; }
    public int? SelectedPublishedOptionId { get; set; }
}

public class SaveStudentAnswersInput
{
    public long AttemptId { get; set; }
    public List<StudentAnswerItemInput> Answers { get; set; } = new();
}

public class SubmitAttemptInput
{
    public long AttemptId { get; set; }
    public bool IsAutoSubmit { get; set; }
    public List<StudentAnswerItemInput> FinalAnswers { get; set; }
}

public class StudentAttemptResultDto
{
    public long AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamTitle { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public int DurationUsedSeconds { get; set; }
    public AttemptStatus Status { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }
    public decimal Score { get; set; }
    public List<PartResultBreakdownDto> PartBreakdowns { get; set; } = new();
}

public class PartResultBreakdownDto
{
    public byte PartNumber { get; set; }
    public string Title { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }
}

public class StudentAccountDto
{
    public long Id { get; set; }
    public string StudentCode { get; set; }
    public string FullName { get; set; }
    public string EmailAddress { get; set; }
    public bool IsActive { get; set; }
    public int AttemptCount { get; set; }
}

public class CreateStudentAccountInput
{
    public string StudentCode { get; set; }
    public string Surname { get; set; }
    public string Name { get; set; }
    public string Password { get; set; }
}
