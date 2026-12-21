using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using TOEIC.Authorization.Users;

namespace TOEIC.Exams;

[Table("Exams")]
public class Exam : FullAuditedEntity<int>
{
    [Required]
    [StringLength(256)]
    public string Title { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    public int DurationMinutes { get; set; } = 75;

    public int TotalQuestions { get; set; } = 100;

    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    [StringLength(260)]
    public string SourceFileName { get; set; }

    public DateTime? PublishedAtUtc { get; set; }

    public long? PublishedByUserId { get; set; }

    [ForeignKey(nameof(PublishedByUserId))]
    public virtual User PublishedByUser { get; set; }

    public virtual ICollection<ExamPart> Parts { get; set; } = new List<ExamPart>();
    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
    public virtual ICollection<PublishedExamQuestion> PublishedQuestions { get; set; } = new List<PublishedExamQuestion>();
    public virtual ICollection<ExamAttempt> Attempts { get; set; } = new List<ExamAttempt>();
}

[Table("ExamParts")]
public class ExamPart : Entity<int>
{
    public int ExamId { get; set; }

    [ForeignKey(nameof(ExamId))]
    public virtual Exam Exam { get; set; }

    public byte PartNumber { get; set; } // 5, 6, 7

    [Required]
    [StringLength(100)]
    public string Title { get; set; }

    public string Directions { get; set; }

    public int DisplayOrder { get; set; }

    public virtual ICollection<QuestionGroup> Groups { get; set; } = new List<QuestionGroup>();
    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}

[Table("QuestionGroups")]
public class QuestionGroup : Entity<int>
{
    public int ExamPartId { get; set; }

    [ForeignKey(nameof(ExamPartId))]
    public virtual ExamPart ExamPart { get; set; }

    [Required]
    [StringLength(50)]
    public string GroupCode { get; set; }

    [StringLength(500)]
    public string Instruction { get; set; }

    public int GroupOrder { get; set; }

    public virtual ICollection<Passage> Passages { get; set; } = new List<Passage>();
    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}

[Table("Passages")]
public class Passage : Entity<int>
{
    public int QuestionGroupId { get; set; }

    [ForeignKey(nameof(QuestionGroupId))]
    public virtual QuestionGroup QuestionGroup { get; set; }

    public int PassageOrder { get; set; }

    [StringLength(50)]
    public string PassageType { get; set; }

    [StringLength(256)]
    public string Title { get; set; }

    public string ContentHtml { get; set; }

    public string ContentPlainText { get; set; }

    public virtual ICollection<PassageImage> Images { get; set; } = new List<PassageImage>();
}

[Table("PassageImages")]
public class PassageImage : Entity<int>
{
    public int PassageId { get; set; }

    [ForeignKey(nameof(PassageId))]
    public virtual Passage Passage { get; set; }

    [Required]
    [StringLength(500)]
    public string ImageUrl { get; set; }

    [StringLength(256)]
    public string Caption { get; set; }

    public int DisplayOrder { get; set; } = 1;

    public int? Width { get; set; }
    public int? Height { get; set; }
}

[Table("Questions")]
public class Question : Entity<int>
{
    public int ExamId { get; set; }

    [ForeignKey(nameof(ExamId))]
    public virtual Exam Exam { get; set; }

    public int ExamPartId { get; set; }

    [ForeignKey(nameof(ExamPartId))]
    public virtual ExamPart ExamPart { get; set; }

    public int? QuestionGroupId { get; set; }

    [ForeignKey(nameof(QuestionGroupId))]
    public virtual QuestionGroup QuestionGroup { get; set; }

    public int QuestionNumber { get; set; }

    public string Content { get; set; }

    public string Hint { get; set; }

    public bool AllowShuffleQuestion { get; set; }

    public bool AllowShuffleAnswers { get; set; } = true;

    [StringLength(64)]
    public string ContentHash { get; set; }

    public virtual ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

[Table("QuestionOptions")]
public class QuestionOption : Entity<int>
{
    public int QuestionId { get; set; }

    [ForeignKey(nameof(QuestionId))]
    public virtual Question Question { get; set; }

    [Required]
    [StringLength(1)]
    public string OptionLabel { get; set; } // A, B, C, D

    [Required]
    [StringLength(1000)]
    public string Content { get; set; }

    public bool IsCorrect { get; set; }
}

[Table("PublishedExamQuestions")]
public class PublishedExamQuestion : Entity<int>
{
    public int ExamId { get; set; }

    [ForeignKey(nameof(ExamId))]
    public virtual Exam Exam { get; set; }

    public int OriginalQuestionId { get; set; }

    [ForeignKey(nameof(OriginalQuestionId))]
    public virtual Question OriginalQuestion { get; set; }

    public int DisplayQuestionNumber { get; set; }

    public int DisplayOrder { get; set; }

    public virtual ICollection<PublishedQuestionOption> Options { get; set; } = new List<PublishedQuestionOption>();
}

[Table("PublishedQuestionOptions")]
public class PublishedQuestionOption : Entity<int>
{
    public int PublishedExamQuestionId { get; set; }

    [ForeignKey(nameof(PublishedExamQuestionId))]
    public virtual PublishedExamQuestion PublishedExamQuestion { get; set; }

    public int OriginalOptionId { get; set; }

    [ForeignKey(nameof(OriginalOptionId))]
    public virtual QuestionOption OriginalOption { get; set; }

    [Required]
    [StringLength(1)]
    public string DisplayLabel { get; set; } // A, B, C, D

    public bool IsCorrect { get; set; }
}

[Table("ExamAttempts")]
public class ExamAttempt : Entity<long>
{
    public int ExamId { get; set; }

    [ForeignKey(nameof(ExamId))]
    public virtual Exam Exam { get; set; }

    public long StudentUserId { get; set; }

    [ForeignKey(nameof(StudentUserId))]
    public virtual User StudentUser { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? SubmittedAtUtc { get; set; }

    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;

    public int TotalQuestions { get; set; } = 100;

    public int CorrectCount { get; set; }

    public int WrongCount { get; set; }

    public int SkippedCount { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal Score { get; set; }

    public virtual ICollection<ExamAttemptAnswer> Answers { get; set; } = new List<ExamAttemptAnswer>();
}

[Table("ExamAttemptAnswers")]
public class ExamAttemptAnswer : Entity<long>
{
    public long ExamAttemptId { get; set; }

    [ForeignKey(nameof(ExamAttemptId))]
    public virtual ExamAttempt ExamAttempt { get; set; }

    public int PublishedExamQuestionId { get; set; }

    [ForeignKey(nameof(PublishedExamQuestionId))]
    public virtual PublishedExamQuestion PublishedExamQuestion { get; set; }

    public int OriginalQuestionId { get; set; }

    [ForeignKey(nameof(OriginalQuestionId))]
    public virtual Question OriginalQuestion { get; set; }

    public int? SelectedPublishedOptionId { get; set; }

    [ForeignKey(nameof(SelectedPublishedOptionId))]
    public virtual PublishedQuestionOption SelectedPublishedOption { get; set; }

    public int? SelectedOriginalOptionId { get; set; }

    [ForeignKey(nameof(SelectedOriginalOptionId))]
    public virtual QuestionOption SelectedOriginalOption { get; set; }

    public bool? IsCorrect { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
