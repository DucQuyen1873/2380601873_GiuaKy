using System;
using System.Collections.Generic;
using TOEIC.Exams;

namespace TOEIC.Exams.Dto;

public class ExamListItemDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public ExamStatus Status { get; set; }
    public string SourceFileName { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public decimal? AverageScore { get; set; }
    public bool CanEditOrDelete { get; set; }
}

public class DashboardSummaryDto
{
    public int TotalExams { get; set; }
    public int PublishedExams { get; set; }
    public int DraftExams { get; set; }
    public int TotalAttempts { get; set; }
    public decimal AverageScore { get; set; }
    public List<ExamListItemDto> Exams { get; set; } = new();
}

public class ImportValidationErrorDto
{
    public int? PartNumber { get; set; }
    public int? QuestionNumber { get; set; }
    public string Field { get; set; }
    public string Reason { get; set; }
}

public class ParsedExamDto
{
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
    public string SourceFileName { get; set; }
    public List<ParsedPartDto> Parts { get; set; } = new();
}

public class ParsedPartDto
{
    public byte PartNumber { get; set; }
    public string Title { get; set; }
    public List<ParsedGroupDto> Groups { get; set; } = new();
    public List<ParsedQuestionDto> StandaloneQuestions { get; set; } = new();
}

public class ParsedGroupDto
{
    public string GroupCode { get; set; }
    public string Instruction { get; set; }
    public int GroupOrder { get; set; }
    public List<ParsedPassageDto> Passages { get; set; } = new();
    public List<ParsedQuestionDto> Questions { get; set; } = new();
}

public class ParsedPassageDto
{
    public int PassageOrder { get; set; }
    public string PassageType { get; set; }
    public string ContentHtml { get; set; }
    public string ContentPlainText { get; set; }
    public List<ParsedImageDto> Images { get; set; } = new();
}

public class ParsedImageDto
{
    public string FileName { get; set; }
    public string TempUrl { get; set; }
    public string TempDiskPath { get; set; }
    public int DisplayOrder { get; set; }
}

public class ParsedQuestionDto
{
    public int TempIndex { get; set; }
    public byte PartNumber { get; set; }
    public int QuestionNumber { get; set; }
    public string Content { get; set; }
    public string OptionA { get; set; }
    public string OptionB { get; set; }
    public string OptionC { get; set; }
    public string OptionD { get; set; }
    public string CorrectAnswer { get; set; }
    public string Hint { get; set; }
    public int? ShuffleQ { get; set; }
    public int? ShuffleA { get; set; }
}

public class DocxImportResultDto
{
    public bool Success { get; set; }
    public int? ExamId { get; set; }
    public string DraftToken { get; set; }
    public string SourceFileName { get; set; }
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
    public int QuestionCount { get; set; }
    public List<ImportValidationErrorDto> Errors { get; set; } = new();
    public List<ParsedQuestionDto> EditableQuestions { get; set; } = new();
}

public class FixDraftQuestionInput
{
    public string DraftToken { get; set; }
    public int TempIndex { get; set; }
    public int QuestionNumber { get; set; }
    public string Content { get; set; }
    public string OptionA { get; set; }
    public string OptionB { get; set; }
    public string OptionC { get; set; }
    public string OptionD { get; set; }
    public string CorrectAnswer { get; set; }
    public string Hint { get; set; }
    public int ShuffleQ { get; set; }
    public int ShuffleA { get; set; }
}

public class ExamPreviewDto
{
    public int Id { get; set; }
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public ExamStatus Status { get; set; }
    public bool CanEdit { get; set; }
    public int AttemptCount { get; set; }
    public List<PreviewPartDto> Parts { get; set; } = new();
}

public class PreviewPartDto
{
    public int Id { get; set; }
    public byte PartNumber { get; set; }
    public string Title { get; set; }
    public List<PreviewQuestionDto> StandaloneQuestions { get; set; } = new();
    public List<PreviewGroupDto> Groups { get; set; } = new();
}

public class PreviewGroupDto
{
    public int Id { get; set; }
    public string GroupCode { get; set; }
    public string Instruction { get; set; }
    public int GroupOrder { get; set; }
    public List<PreviewPassageDto> Passages { get; set; } = new();
    public List<PreviewQuestionDto> Questions { get; set; } = new();
}

public class PreviewPassageDto
{
    public int Id { get; set; }
    public int PassageOrder { get; set; }
    public string PassageType { get; set; }
    public string ContentHtml { get; set; }
    public List<string> ImageUrls { get; set; } = new();
}

public class PreviewQuestionDto
{
    public int Id { get; set; }
    public byte PartNumber { get; set; }
    public int QuestionNumber { get; set; }
    public int? PublishedDisplayNumber { get; set; }
    public string Content { get; set; }
    public string OptionA { get; set; }
    public string OptionB { get; set; }
    public string OptionC { get; set; }
    public string OptionD { get; set; }
    public string CorrectAnswer { get; set; }
    public string Hint { get; set; }
    public bool AllowShuffleQuestion { get; set; }
    public bool AllowShuffleAnswers { get; set; }
}

public class UpdateQuestionInput
{
    public int ExamId { get; set; }
    public int QuestionId { get; set; }
    public string Content { get; set; }
    public string OptionA { get; set; }
    public string OptionB { get; set; }
    public string OptionC { get; set; }
    public string OptionD { get; set; }
    public string CorrectAnswer { get; set; }
    public string Hint { get; set; }
    public bool AllowShuffleQuestion { get; set; }
    public bool AllowShuffleAnswers { get; set; }
}

public class UpdateExamMetaInput
{
    public int ExamId { get; set; }
    public string Title { get; set; }
    public int DurationMinutes { get; set; }
}

public class ExamStatisticsDto
{
    public int ExamId { get; set; }
    public string ExamTitle { get; set; }
    public ExamStatus Status { get; set; }
    public int TotalAttempts { get; set; }
    public int SubmittedAttempts { get; set; }
    public int AutoSubmittedAttempts { get; set; }
    public decimal AverageScore { get; set; }
    public decimal HighestScore { get; set; }
    public decimal LowestScore { get; set; }
    public decimal AverageSkipped { get; set; }
    public List<TopWrongQuestionDto> TopWrongQuestions { get; set; } = new();
    public List<StudentAttemptSummaryDto> RecentAttempts { get; set; } = new();
}

public class TopWrongQuestionDto
{
    public int Rank { get; set; }
    public int OriginalQuestionId { get; set; }
    public byte PartNumber { get; set; }
    public int OriginalQuestionNumber { get; set; }
    public string ContentSnippet { get; set; }
    public int TotalAttempts { get; set; }
    public int WrongCount { get; set; }
    public decimal WrongRatePercent { get; set; }
    public int SkippedCount { get; set; }
    public decimal SkippedRatePercent { get; set; }
}

public class StudentAttemptSummaryDto
{
    public long AttemptId { get; set; }
    public string StudentCode { get; set; }
    public string StudentName { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public AttemptStatus Status { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int SkippedCount { get; set; }
    public decimal Score { get; set; }
}
