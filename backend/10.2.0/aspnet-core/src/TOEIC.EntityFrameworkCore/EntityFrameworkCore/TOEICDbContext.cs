using Abp.Zero.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;
using TOEIC.Exams;
using TOEIC.MultiTenancy;

namespace TOEIC.EntityFrameworkCore;

public class TOEICDbContext : AbpZeroDbContext<Tenant, Role, User, TOEICDbContext>
{
    public DbSet<Exam> Exams { get; set; }
    public DbSet<ExamPart> ExamParts { get; set; }
    public DbSet<QuestionGroup> QuestionGroups { get; set; }
    public DbSet<Passage> Passages { get; set; }
    public DbSet<PassageImage> PassageImages { get; set; }
    public DbSet<Question> Questions { get; set; }
    public DbSet<QuestionOption> QuestionOptions { get; set; }
    public DbSet<PublishedExamQuestion> PublishedExamQuestions { get; set; }
    public DbSet<PublishedQuestionOption> PublishedQuestionOptions { get; set; }
    public DbSet<ExamAttempt> ExamAttempts { get; set; }
    public DbSet<ExamAttemptAnswer> ExamAttemptAnswers { get; set; }

    public TOEICDbContext(DbContextOptions<TOEICDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.StudentCode)
                .IsUnique()
                .HasFilter("[StudentCode] IS NOT NULL AND [IsDeleted] = 0");
        });

        modelBuilder.Entity<Exam>(e =>
        {
            e.HasIndex(x => new { x.Status, x.IsDeleted });
            e.HasOne(x => x.PublishedByUser)
                .WithMany()
                .HasForeignKey(x => x.PublishedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamPart>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.PartNumber }).IsUnique();
            e.HasOne(x => x.Exam)
                .WithMany(x => x.Parts)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuestionGroup>(e =>
        {
            e.HasIndex(x => new { x.ExamPartId, x.GroupOrder }).IsUnique();
            e.HasOne(x => x.ExamPart)
                .WithMany(x => x.Groups)
                .HasForeignKey(x => x.ExamPartId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Passage>(e =>
        {
            e.HasIndex(x => new { x.QuestionGroupId, x.PassageOrder }).IsUnique();
            e.HasOne(x => x.QuestionGroup)
                .WithMany(x => x.Passages)
                .HasForeignKey(x => x.QuestionGroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PassageImage>(e =>
        {
            e.HasIndex(x => new { x.PassageId, x.DisplayOrder });
            e.HasOne(x => x.Passage)
                .WithMany(x => x.Images)
                .HasForeignKey(x => x.PassageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Question>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.QuestionNumber }).IsUnique();
            e.HasIndex(x => new { x.ExamPartId, x.QuestionNumber });
            e.HasOne(x => x.Exam)
                .WithMany(x => x.Questions)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ExamPart)
                .WithMany(x => x.Questions)
                .HasForeignKey(x => x.ExamPartId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.QuestionGroup)
                .WithMany(x => x.Questions)
                .HasForeignKey(x => x.QuestionGroupId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<QuestionOption>(e =>
        {
            e.HasIndex(x => new { x.QuestionId, x.OptionLabel }).IsUnique();
            e.HasIndex(x => x.QuestionId)
                .IsUnique()
                .HasDatabaseName("UX_QuestionOptions_OneCorrectPerQuestion")
                .HasFilter("[IsCorrect] = 1");
            e.HasOne(x => x.Question)
                .WithMany(x => x.Options)
                .HasForeignKey(x => x.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PublishedExamQuestion>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.DisplayQuestionNumber }).IsUnique();
            e.HasIndex(x => new { x.ExamId, x.OriginalQuestionId }).IsUnique();
            e.HasIndex(x => new { x.ExamId, x.DisplayOrder });
            e.HasOne(x => x.Exam)
                .WithMany(x => x.PublishedQuestions)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.OriginalQuestion)
                .WithMany()
                .HasForeignKey(x => x.OriginalQuestionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PublishedQuestionOption>(e =>
        {
            e.HasIndex(x => new { x.PublishedExamQuestionId, x.DisplayLabel }).IsUnique();
            e.HasIndex(x => new { x.PublishedExamQuestionId, x.OriginalOptionId }).IsUnique();
            e.HasIndex(x => x.PublishedExamQuestionId)
                .IsUnique()
                .HasDatabaseName("UX_PublishedOpt_OneCorrectPerQ")
                .HasFilter("[IsCorrect] = 1");
            e.HasOne(x => x.PublishedExamQuestion)
                .WithMany(x => x.Options)
                .HasForeignKey(x => x.PublishedExamQuestionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.OriginalOption)
                .WithMany()
                .HasForeignKey(x => x.OriginalOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(e =>
        {
            e.HasIndex(x => new { x.ExamId, x.StudentUserId, x.Status });
            e.HasIndex(x => new { x.ExamId, x.Status });
            e.HasOne(x => x.Exam)
                .WithMany(x => x.Attempts)
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.StudentUser)
                .WithMany()
                .HasForeignKey(x => x.StudentUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttemptAnswer>(e =>
        {
            e.HasIndex(x => new { x.ExamAttemptId, x.PublishedExamQuestionId }).IsUnique();
            e.HasIndex(x => new { x.OriginalQuestionId, x.IsCorrect });
            e.HasOne(x => x.ExamAttempt)
                .WithMany(x => x.Answers)
                .HasForeignKey(x => x.ExamAttemptId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PublishedExamQuestion)
                .WithMany()
                .HasForeignKey(x => x.PublishedExamQuestionId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OriginalQuestion)
                .WithMany()
                .HasForeignKey(x => x.OriginalQuestionId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SelectedPublishedOption)
                .WithMany()
                .HasForeignKey(x => x.SelectedPublishedOptionId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SelectedOriginalOption)
                .WithMany()
                .HasForeignKey(x => x.SelectedOriginalOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
