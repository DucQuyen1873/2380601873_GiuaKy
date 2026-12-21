using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TOEIC.Authorization;
using TOEIC.Authorization.Roles;
using TOEIC.Exams.Dto;

namespace TOEIC.Exams;

public interface IStudentExamAppService
{
    Task<List<StudentPublishedExamDto>> GetPublishedExamsAsync();
    Task<StudentExamPaperDto> StartOrResumeAttemptAsync(int examId);
    Task<object> SaveAnswersAsync(SaveStudentAnswersInput input);
    Task<StudentAttemptResultDto> SubmitAttemptAsync(SubmitAttemptInput input);
    Task<StudentAttemptResultDto> GetAttemptResultAsync(long attemptId);
    Task<List<StudentAttemptResultDto>> GetAttemptHistoryAsync();
}

[AbpAuthorize(PermissionNames.Pages_StudentExam)]
public class StudentExamAppService : TOEICAppServiceBase, IStudentExamAppService
{
    private readonly IRepository<Exam, int> _examRepo;
    private readonly IRepository<ExamPart, int> _partRepo;
    private readonly IRepository<PublishedExamQuestion, int> _pubQuestionRepo;
    private readonly IRepository<PublishedQuestionOption, int> _pubOptionRepo;
    private readonly IRepository<ExamAttempt, long> _attemptRepo;
    private readonly IRepository<ExamAttemptAnswer, long> _answerRepo;

    public StudentExamAppService(
        IRepository<Exam, int> examRepo,
        IRepository<ExamPart, int> partRepo,
        IRepository<PublishedExamQuestion, int> pubQuestionRepo,
        IRepository<PublishedQuestionOption, int> pubOptionRepo,
        IRepository<ExamAttempt, long> attemptRepo,
        IRepository<ExamAttemptAnswer, long> answerRepo)
    {
        _examRepo = examRepo;
        _partRepo = partRepo;
        _pubQuestionRepo = pubQuestionRepo;
        _pubOptionRepo = pubOptionRepo;
        _attemptRepo = attemptRepo;
        _answerRepo = answerRepo;
    }

    private async Task EnsureStudentRoleAsync()
    {
        var user = await GetCurrentUserAsync();
        if (!await UserManager.IsInRoleAsync(user, StaticRoleNames.Tenants.Student))
        {
            throw new AbpAuthorizationException("Chỉ tài khoản Sinh viên mới có quyền thực hiện chức năng thi.");
        }
    }

    public async Task<List<StudentPublishedExamDto>> GetPublishedExamsAsync()
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;
        var nowUtc = DateTime.UtcNow;

        var exams = await _examRepo.GetAll()
            .Where(e => e.Status == ExamStatus.Published)
            .OrderByDescending(e => e.PublishedAtUtc)
            .ToListAsync();

        var activeAttempts = await _attemptRepo.GetAll()
            .Where(a => a.StudentUserId == studentId && a.Status == AttemptStatus.InProgress)
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .ToListAsync();

        // Auto-submit any expired in-progress attempt
        bool anyExpired = false;
        foreach (var att in activeAttempts.Where(a => a.ExpiresAtUtc <= nowUtc))
        {
            var ex = exams.FirstOrDefault(e => e.Id == att.ExamId);
            ExamAppService.GradeAttemptEntity(att, ex?.TotalQuestions ?? att.TotalQuestions, AttemptStatus.AutoSubmitted, att.ExpiresAtUtc);
            anyExpired = true;
        }
        if (anyExpired)
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        var stillActiveByExam = activeAttempts
            .Where(a => a.Status == AttemptStatus.InProgress && a.ExpiresAtUtc > nowUtc)
            .GroupBy(a => a.ExamId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.StartedAtUtc).First());

        return exams.Select(e =>
        {
            stillActiveByExam.TryGetValue(e.Id, out var active);
            return new StudentPublishedExamDto
            {
                Id = e.Id,
                Title = e.Title,
                DurationMinutes = e.DurationMinutes,
                TotalQuestions = e.TotalQuestions,
                PublishedAtUtc = e.PublishedAtUtc,
                ActiveAttemptId = active?.Id,
                RemainingSeconds = active != null ? Math.Max(0, (int)(active.ExpiresAtUtc - nowUtc).TotalSeconds) : null
            };
        }).ToList();
    }

    [UnitOfWork]
    public virtual async Task<StudentExamPaperDto> StartOrResumeAttemptAsync(int examId)
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;
        var nowUtc = DateTime.UtcNow;

        var exam = await _examRepo.FirstOrDefaultAsync(e => e.Id == examId && e.Status == ExamStatus.Published);
        if (exam == null)
        {
            throw new UserFriendlyException("Đề thi không tồn tại hoặc chưa được xuất bản.");
        }

        // Check existing InProgress attempt — DO NOT reset server timer!
        var attempt = await _attemptRepo.GetAll()
            .Where(a => a.ExamId == examId && a.StudentUserId == studentId && a.Status == AttemptStatus.InProgress)
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .OrderByDescending(a => a.StartedAtUtc)
            .FirstOrDefaultAsync();

        if (attempt != null && attempt.ExpiresAtUtc <= nowUtc)
        {
            // Expired while student was away -> auto submit and lock!
            ExamAppService.GradeAttemptEntity(attempt, exam.TotalQuestions, AttemptStatus.AutoSubmitted, attempt.ExpiresAtUtc);
            await CurrentUnitOfWork.SaveChangesAsync();
            attempt = null;
        }

        if (attempt == null)
        {
            attempt = new ExamAttempt
            {
                ExamId = exam.Id,
                StudentUserId = studentId,
                StartedAtUtc = nowUtc,
                ExpiresAtUtc = nowUtc.AddMinutes(exam.DurationMinutes),
                Status = AttemptStatus.InProgress,
                TotalQuestions = exam.TotalQuestions,
                SkippedCount = exam.TotalQuestions
            };
            await _attemptRepo.InsertAsync(attempt);
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        return await BuildStudentExamPaperDtoAsync(exam, attempt, nowUtc);
    }

    [UnitOfWork]
    public virtual async Task<object> SaveAnswersAsync(SaveStudentAnswersInput input)
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;
        var nowUtc = DateTime.UtcNow;

        var attempt = await _attemptRepo.GetAll()
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .FirstOrDefaultAsync(a => a.Id == input.AttemptId && a.StudentUserId == studentId);

        if (attempt == null) throw new UserFriendlyException("Không tìm thấy lượt làm bài.");
        if (attempt.Status != AttemptStatus.InProgress)
            throw new UserFriendlyException("Bài thi đã kết thúc và bị khóa chọn đáp án.");

        if (nowUtc > attempt.ExpiresAtUtc)
        {
            ExamAppService.GradeAttemptEntity(attempt, attempt.TotalQuestions, AttemptStatus.AutoSubmitted, attempt.ExpiresAtUtc);
            await CurrentUnitOfWork.SaveChangesAsync();
            return new
            {
                Locked = true,
                AutoSubmitted = true,
                RemainingSeconds = 0,
                ServerUtcNow = nowUtc
            };
        }

        await UpsertAnswersAsync(attempt, input.Answers, nowUtc);
        await CurrentUnitOfWork.SaveChangesAsync();

        return new
        {
            Locked = false,
            AutoSubmitted = false,
            RemainingSeconds = Math.Max(0, (int)(attempt.ExpiresAtUtc - nowUtc).TotalSeconds),
            ServerUtcNow = nowUtc,
            SavedCount = attempt.Answers.Count(a => a.SelectedPublishedOptionId.HasValue)
        };
    }

    [UnitOfWork]
    public virtual async Task<StudentAttemptResultDto> SubmitAttemptAsync(SubmitAttemptInput input)
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;
        var nowUtc = DateTime.UtcNow;

        var attempt = await _attemptRepo.GetAll()
            .Include(a => a.Exam)
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .FirstOrDefaultAsync(a => a.Id == input.AttemptId && a.StudentUserId == studentId);

        if (attempt == null) throw new UserFriendlyException("Không tìm thấy lượt làm bài.");

        if (attempt.Status != AttemptStatus.InProgress)
        {
            return await BuildResultDtoAsync(attempt);
        }

        // Apply final buffered answers (supports offline retry when network returns!)
        if (input.FinalAnswers != null && input.FinalAnswers.Any())
        {
            await UpsertAnswersAsync(attempt, input.FinalAnswers, nowUtc);
            await CurrentUnitOfWork.SaveChangesAsync();

            // Reload navigation SelectedPublishedOption for newly upserted rows
            attempt = await _attemptRepo.GetAll()
                .Include(a => a.Exam)
                .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
                .FirstAsync(a => a.Id == attempt.Id);
        }

        var isAuto = input.IsAutoSubmit || nowUtc >= attempt.ExpiresAtUtc;
        var finalStatus = isAuto ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted;
        var submitTime = nowUtc > attempt.ExpiresAtUtc ? attempt.ExpiresAtUtc : nowUtc;

        ExamAppService.GradeAttemptEntity(attempt, attempt.Exam.TotalQuestions, finalStatus, submitTime);
        await CurrentUnitOfWork.SaveChangesAsync();

        return await BuildResultDtoAsync(attempt);
    }

    public async Task<StudentAttemptResultDto> GetAttemptResultAsync(long attemptId)
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;

        var attempt = await _attemptRepo.GetAll()
            .Include(a => a.Exam)
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentUserId == studentId);

        if (attempt == null) throw new UserFriendlyException("Không tìm thấy kết quả bài thi.");
        if (attempt.Status == AttemptStatus.InProgress)
            throw new UserFriendlyException("Bài thi chưa được nộp.");

        return await BuildResultDtoAsync(attempt);
    }

    public async Task<List<StudentAttemptResultDto>> GetAttemptHistoryAsync()
    {
        await EnsureStudentRoleAsync();
        var studentId = AbpSession.UserId.Value;

        var attempts = await _attemptRepo.GetAll()
            .Where(a => a.StudentUserId == studentId && a.Status != AttemptStatus.InProgress)
            .Include(a => a.Exam)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Take(30)
            .ToListAsync();

        return attempts.Select(a => new StudentAttemptResultDto
        {
            AttemptId = a.Id,
            ExamId = a.ExamId,
            ExamTitle = a.Exam?.Title,
            StartedAtUtc = a.StartedAtUtc,
            SubmittedAtUtc = a.SubmittedAtUtc ?? a.ExpiresAtUtc,
            DurationUsedSeconds = (int)Math.Max(0, ((a.SubmittedAtUtc ?? a.ExpiresAtUtc) - a.StartedAtUtc).TotalSeconds),
            Status = a.Status,
            TotalQuestions = a.TotalQuestions,
            CorrectCount = a.CorrectCount,
            WrongCount = a.WrongCount,
            SkippedCount = a.SkippedCount,
            Score = a.Score
        }).ToList();
    }

    private async Task UpsertAnswersAsync(ExamAttempt attempt, List<StudentAnswerItemInput> items, DateTime nowUtc)
    {
        if (items == null || !items.Any()) return;

        var pubQuestions = await _pubQuestionRepo.GetAll()
            .Where(pq => pq.ExamId == attempt.ExamId)
            .Include(pq => pq.Options)
            .ToDictionaryAsync(pq => pq.Id);

        var existingByPubQ = attempt.Answers.ToDictionary(a => a.PublishedExamQuestionId);

        foreach (var item in items)
        {
            if (!pubQuestions.TryGetValue(item.PublishedExamQuestionId, out var pubQ)) continue;

            PublishedQuestionOption selectedOpt = null;
            if (item.SelectedPublishedOptionId.HasValue)
            {
                selectedOpt = pubQ.Options.FirstOrDefault(o => o.Id == item.SelectedPublishedOptionId.Value);
                if (selectedOpt == null) continue; // ignore invalid option id
            }

            if (existingByPubQ.TryGetValue(pubQ.Id, out var existing))
            {
                existing.SelectedPublishedOptionId = selectedOpt?.Id;
                existing.SelectedOriginalOptionId = selectedOpt?.OriginalOptionId;
                existing.UpdatedAtUtc = nowUtc;
            }
            else
            {
                var newAns = new ExamAttemptAnswer
                {
                    ExamAttemptId = attempt.Id,
                    PublishedExamQuestionId = pubQ.Id,
                    OriginalQuestionId = pubQ.OriginalQuestionId,
                    SelectedPublishedOptionId = selectedOpt?.Id,
                    SelectedOriginalOptionId = selectedOpt?.OriginalOptionId,
                    UpdatedAtUtc = nowUtc
                };
                await _answerRepo.InsertAsync(newAns);
                if (!attempt.Answers.Contains(newAns))
                {
                    attempt.Answers.Add(newAns);
                }
                existingByPubQ[pubQ.Id] = newAns;
            }
        }
    }

    private async Task<StudentExamPaperDto> BuildStudentExamPaperDtoAsync(Exam exam, ExamAttempt attempt, DateTime nowUtc)
    {
        var parts = await _partRepo.GetAll()
            .Where(p => p.ExamId == exam.Id)
            .Include(p => p.Groups).ThenInclude(g => g.Passages).ThenInclude(pa => pa.Images)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync();

        var publishedQuestions = await _pubQuestionRepo.GetAll()
            .Where(pq => pq.ExamId == exam.Id)
            .Include(pq => pq.OriginalQuestion).ThenInclude(oq => oq.ExamPart)
            .Include(pq => pq.Options).ThenInclude(po => po.OriginalOption)
            .OrderBy(pq => pq.DisplayOrder)
            .ToListAsync();

        StudentQuestionDto MapStudentQ(PublishedExamQuestion pq) => new()
        {
            PublishedExamQuestionId = pq.Id,
            PartNumber = pq.OriginalQuestion.ExamPart.PartNumber,
            DisplayQuestionNumber = pq.DisplayQuestionNumber,
            DisplayOrder = pq.DisplayOrder,
            Content = pq.OriginalQuestion.Content,
            // NEVER include IsCorrect or Hint!
            Options = pq.Options
                .OrderBy(o => o.DisplayLabel, StringComparer.Ordinal)
                .Select(o => new StudentOptionDto
                {
                    PublishedQuestionOptionId = o.Id,
                    DisplayLabel = o.DisplayLabel,
                    Content = o.OriginalOption.Content
                }).ToList()
        };

        var partDtos = new List<StudentPartDto>();
        foreach (var part in parts)
        {
            var partPubQs = publishedQuestions
                .Where(pq => pq.OriginalQuestion.ExamPartId == part.Id)
                .OrderBy(pq => pq.DisplayOrder)
                .ToList();

            var pDto = new StudentPartDto
            {
                PartNumber = part.PartNumber,
                Title = part.Title,
                StandaloneQuestions = partPubQs
                    .Where(pq => pq.OriginalQuestion.QuestionGroupId == null)
                    .Select(MapStudentQ)
                    .ToList(),
                Groups = part.Groups.OrderBy(g => g.GroupOrder).Select(g => new StudentGroupDto
                {
                    Id = g.Id,
                    GroupCode = g.GroupCode,
                    Instruction = g.Instruction,
                    GroupOrder = g.GroupOrder,
                    Passages = g.Passages.OrderBy(pa => pa.PassageOrder).Select(pa => new StudentPassageDto
                    {
                        Id = pa.Id,
                        PassageOrder = pa.PassageOrder,
                        PassageType = pa.PassageType,
                        ContentHtml = pa.ContentHtml,
                        ImageUrls = pa.Images.OrderBy(i => i.DisplayOrder).Select(i => i.ImageUrl).ToList()
                    }).ToList(),
                    Questions = partPubQs
                        .Where(pq => pq.OriginalQuestion.QuestionGroupId == g.Id)
                        .Select(MapStudentQ)
                        .ToList()
                }).ToList()
            };
            partDtos.Add(pDto);
        }

        var savedMap = attempt.Answers
            .Where(a => a.SelectedPublishedOptionId.HasValue)
            .ToDictionary(a => a.PublishedExamQuestionId, a => a.SelectedPublishedOptionId.Value);

        return new StudentExamPaperDto
        {
            AttemptId = attempt.Id,
            ExamId = exam.Id,
            Title = exam.Title,
            DurationMinutes = exam.DurationMinutes,
            TotalQuestions = exam.TotalQuestions,
            StartedAtUtc = DateTime.SpecifyKind(attempt.StartedAtUtc, DateTimeKind.Utc),
            ExpiresAtUtc = DateTime.SpecifyKind(attempt.ExpiresAtUtc, DateTimeKind.Utc),
            ServerUtcNow = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc),
            RemainingSeconds = Math.Max(0, (int)(attempt.ExpiresAtUtc - nowUtc).TotalSeconds),
            IsLocked = attempt.Status != AttemptStatus.InProgress || nowUtc >= attempt.ExpiresAtUtc,
            Status = attempt.Status,
            Parts = partDtos,
            SavedAnswers = savedMap
        };
    }

    private async Task<StudentAttemptResultDto> BuildResultDtoAsync(ExamAttempt attempt)
    {
        var pubQuestions = await _pubQuestionRepo.GetAll()
            .Where(pq => pq.ExamId == attempt.ExamId)
            .Include(pq => pq.OriginalQuestion).ThenInclude(oq => oq.ExamPart)
            .ToListAsync();

        var ansByPubQ = attempt.Answers.ToDictionary(a => a.PublishedExamQuestionId);

        var breakdowns = pubQuestions
            .GroupBy(pq => new { pq.OriginalQuestion.ExamPart.PartNumber, pq.OriginalQuestion.ExamPart.Title })
            .OrderBy(g => g.Key.PartNumber)
            .Select(g =>
            {
                int c = 0, w = 0, s = 0;
                foreach (var pq in g)
                {
                    if (ansByPubQ.TryGetValue(pq.Id, out var a) && a.SelectedPublishedOptionId.HasValue)
                    {
                        if (a.IsCorrect == true) c++;
                        else w++;
                    }
                    else
                    {
                        s++;
                    }
                }
                return new PartResultBreakdownDto
                {
                    PartNumber = g.Key.PartNumber,
                    Title = g.Key.Title,
                    TotalQuestions = g.Count(),
                    CorrectCount = c,
                    WrongCount = w,
                    SkippedCount = s
                };
            }).ToList();

        var submittedAt = attempt.SubmittedAtUtc ?? attempt.ExpiresAtUtc;
        return new StudentAttemptResultDto
        {
            AttemptId = attempt.Id,
            ExamId = attempt.ExamId,
            ExamTitle = attempt.Exam?.Title,
            StartedAtUtc = attempt.StartedAtUtc,
            SubmittedAtUtc = submittedAt,
            DurationUsedSeconds = (int)Math.Max(0, (submittedAt - attempt.StartedAtUtc).TotalSeconds),
            Status = attempt.Status,
            TotalQuestions = attempt.TotalQuestions,
            CorrectCount = attempt.CorrectCount,
            WrongCount = attempt.WrongCount,
            SkippedCount = attempt.SkippedCount,
            Score = attempt.Score,
            PartBreakdowns = breakdowns
        };
    }
}
