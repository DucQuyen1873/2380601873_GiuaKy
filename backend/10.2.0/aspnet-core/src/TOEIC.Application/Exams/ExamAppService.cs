using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TOEIC.Authorization;
using TOEIC.Authorization.Roles;
using TOEIC.Authorization.Users;
using TOEIC.Exams.Dto;

namespace TOEIC.Exams;

public interface IExamAppService
{
    Task<DashboardSummaryDto> GetDashboardAsync(string search = null, ExamStatus? status = null);
    Task<DocxImportResultDto> ImportDocxAsync(Stream docxStream, string sourceFileName, string webRootPath);
    DocxImportResultDto GetDraftStatus(string draftToken);
    DocxImportResultDto FixDraftQuestion(FixDraftQuestionInput input);
    Task<DocxImportResultDto> CommitDraftAsync(string draftToken, string webRootPath);
    Task<ExamPreviewDto> GetPreviewAsync(int examId);
    Task UpdateExamMetaAsync(UpdateExamMetaInput input);
    Task UpdateQuestionAsync(UpdateQuestionInput input);
    Task DeleteExamAsync(int examId);
    Task PublishExamAsync(int examId);
    Task<ExamStatisticsDto> GetStatisticsAsync(int examId);
    Task<List<StudentAccountDto>> GetStudentsAsync();
    Task<StudentAccountDto> CreateStudentAsync(CreateStudentAccountInput input);
}

[AbpAuthorize(PermissionNames.Pages_Exams)]
public class ExamAppService : TOEICAppServiceBase, IExamAppService
{
    private readonly IRepository<Exam, int> _examRepo;
    private readonly IRepository<ExamPart, int> _partRepo;
    private readonly IRepository<QuestionGroup, int> _groupRepo;
    private readonly IRepository<Passage, int> _passageRepo;
    private readonly IRepository<PassageImage, int> _imageRepo;
    private readonly IRepository<Question, int> _questionRepo;
    private readonly IRepository<QuestionOption, int> _optionRepo;
    private readonly IRepository<PublishedExamQuestion, int> _pubQuestionRepo;
    private readonly IRepository<PublishedQuestionOption, int> _pubOptionRepo;
    private readonly IRepository<ExamAttempt, long> _attemptRepo;
    private readonly IRepository<ExamAttemptAnswer, long> _answerRepo;
    private readonly ExamDraftStore _draftStore;
    private readonly RoleManager _roleManager;

    public ExamAppService(
        IRepository<Exam, int> examRepo,
        IRepository<ExamPart, int> partRepo,
        IRepository<QuestionGroup, int> groupRepo,
        IRepository<Passage, int> passageRepo,
        IRepository<PassageImage, int> imageRepo,
        IRepository<Question, int> questionRepo,
        IRepository<QuestionOption, int> optionRepo,
        IRepository<PublishedExamQuestion, int> pubQuestionRepo,
        IRepository<PublishedQuestionOption, int> pubOptionRepo,
        IRepository<ExamAttempt, long> attemptRepo,
        IRepository<ExamAttemptAnswer, long> answerRepo,
        ExamDraftStore draftStore,
        RoleManager roleManager)
    {
        _examRepo = examRepo;
        _partRepo = partRepo;
        _groupRepo = groupRepo;
        _passageRepo = passageRepo;
        _imageRepo = imageRepo;
        _questionRepo = questionRepo;
        _optionRepo = optionRepo;
        _pubQuestionRepo = pubQuestionRepo;
        _pubOptionRepo = pubOptionRepo;
        _attemptRepo = attemptRepo;
        _answerRepo = answerRepo;
        _draftStore = draftStore;
        _roleManager = roleManager;
    }

    public async Task<DashboardSummaryDto> GetDashboardAsync(string search = null, ExamStatus? status = null)
    {
        var allExams = await _examRepo.GetAll()
            .Include(e => e.Attempts)
            .OrderByDescending(e => e.CreationTime)
            .ToListAsync();

        var completedAll = allExams.SelectMany(e => e.Attempts)
            .Where(a => a.Status != AttemptStatus.InProgress)
            .ToList();

        var filtered = allExams.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(e => e.Title.ToLowerInvariant().Contains(term));
        }
        if (status.HasValue)
        {
            filtered = filtered.Where(e => e.Status == status.Value);
        }

        var items = filtered.Select(e =>
        {
            var done = e.Attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();
            return new ExamListItemDto
            {
                Id = e.Id,
                Title = e.Title,
                Description = e.Description,
                DurationMinutes = e.DurationMinutes,
                TotalQuestions = e.TotalQuestions,
                Status = e.Status,
                SourceFileName = e.SourceFileName,
                CreationTime = e.CreationTime,
                PublishedAtUtc = e.PublishedAtUtc,
                AttemptCount = e.Attempts.Count,
                AverageScore = done.Any() ? Math.Round(done.Average(a => a.Score), 2) : null,
                CanEditOrDelete = e.Attempts.Count == 0
            };
        }).ToList();

        return new DashboardSummaryDto
        {
            TotalExams = allExams.Count,
            PublishedExams = allExams.Count(e => e.Status == ExamStatus.Published),
            DraftExams = allExams.Count(e => e.Status == ExamStatus.Draft),
            TotalAttempts = completedAll.Count,
            AverageScore = completedAll.Any() ? Math.Round(completedAll.Average(a => a.Score), 2) : 0,
            Exams = items
        };
    }

    public async Task<DocxImportResultDto> ImportDocxAsync(Stream docxStream, string sourceFileName, string webRootPath)
    {
        var draftToken = Guid.NewGuid().ToString("N");
        var tempImgFolder = Path.Combine(webRootPath, "uploads", "drafts", draftToken);

        var (parsed, structuralErrors) = DocxExamParser.Parse(docxStream, sourceFileName, draftToken, tempImgFolder);
        var allErrors = DocxExamParser.Validate(parsed, structuralErrors);

        if (allErrors.Any())
        {
            // NEVER write anything to SQL Server while there are errors! Keep only in memory/temp.
            var entry = new ExamDraftEntry
            {
                DraftToken = draftToken,
                ParsedExam = parsed,
                StructuralErrors = structuralErrors,
                TempImageFolder = tempImgFolder
            };
            _draftStore.SaveDraft(entry);
            return BuildDraftResponse(entry, allErrors);
        }

        // Valid (0 errors): persist atomically in a single UnitOfWork transaction
        int examId = await PersistParsedExamInTransactionAsync(parsed, tempImgFolder, webRootPath);
        TryDeleteFolder(tempImgFolder);

        return new DocxImportResultDto
        {
            Success = true,
            ExamId = examId,
            SourceFileName = parsed.SourceFileName,
            Title = parsed.Title,
            DurationMinutes = parsed.DurationMinutes,
            QuestionCount = CountQuestions(parsed)
        };
    }

    public DocxImportResultDto GetDraftStatus(string draftToken)
    {
        var entry = _draftStore.GetDraft(draftToken);
        if (entry == null)
        {
            throw new UserFriendlyException("Phiên import tạm đã hết hạn hoặc không tồn tại. Vui lòng upload lại file .docx.");
        }
        var errors = DocxExamParser.Validate(entry.ParsedExam, entry.StructuralErrors);
        return BuildDraftResponse(entry, errors);
    }

    public DocxImportResultDto FixDraftQuestion(FixDraftQuestionInput input)
    {
        var entry = _draftStore.GetDraft(input.DraftToken);
        if (entry == null)
        {
            throw new UserFriendlyException("Phiên import tạm đã hết hạn. Vui lòng upload lại file .docx.");
        }

        var target = GetAllQuestions(entry.ParsedExam).FirstOrDefault(q => q.TempIndex == input.TempIndex);
        if (target == null)
        {
            throw new UserFriendlyException($"Không tìm thấy câu hỏi cần sửa (TempIndex={input.TempIndex}).");
        }

        target.QuestionNumber = input.QuestionNumber;
        target.Content = input.Content?.Trim() ?? string.Empty;
        target.OptionA = input.OptionA?.Trim();
        target.OptionB = input.OptionB?.Trim();
        target.OptionC = input.OptionC?.Trim();
        target.OptionD = input.OptionD?.Trim();
        target.CorrectAnswer = input.CorrectAnswer?.Trim().ToUpperInvariant();
        target.Hint = input.Hint?.Trim();
        target.ShuffleQ = input.ShuffleQ;
        target.ShuffleA = input.ShuffleA;

        // Clear structural errors related only to this question if resolved
        var errors = DocxExamParser.Validate(entry.ParsedExam, entry.StructuralErrors);
        return BuildDraftResponse(entry, errors);
    }

    public async Task<DocxImportResultDto> CommitDraftAsync(string draftToken, string webRootPath)
    {
        var entry = _draftStore.GetDraft(draftToken);
        if (entry == null)
        {
            throw new UserFriendlyException("Phiên import tạm đã hết hạn. Vui lòng upload lại file .docx.");
        }

        var errors = DocxExamParser.Validate(entry.ParsedExam, entry.StructuralErrors);
        if (errors.Any())
        {
            return BuildDraftResponse(entry, errors);
        }

        int examId = await PersistParsedExamInTransactionAsync(entry.ParsedExam, entry.TempImageFolder, webRootPath);
        _draftStore.RemoveDraft(draftToken, deleteTempFiles: true);

        return new DocxImportResultDto
        {
            Success = true,
            ExamId = examId,
            SourceFileName = entry.ParsedExam.SourceFileName,
            Title = entry.ParsedExam.Title,
            DurationMinutes = entry.ParsedExam.DurationMinutes,
            QuestionCount = CountQuestions(entry.ParsedExam)
        };
    }

    [UnitOfWork]
    protected virtual async Task<int> PersistParsedExamInTransactionAsync(
        ParsedExamDto parsed,
        string tempImgFolder,
        string webRootPath)
    {
        var exam = new Exam
        {
            Title = parsed.Title.Trim(),
            DurationMinutes = parsed.DurationMinutes,
            TotalQuestions = CountQuestions(parsed),
            Status = ExamStatus.Draft,
            SourceFileName = parsed.SourceFileName
        };

        await _examRepo.InsertAsync(exam);
        await CurrentUnitOfWork.SaveChangesAsync(); // get exam.Id

        var finalImgFolder = Path.Combine(webRootPath, "uploads", "exams", exam.Id.ToString());
        Directory.CreateDirectory(finalImgFolder);

        int partOrder = 1;
        foreach (var pDto in parsed.Parts.OrderBy(p => p.PartNumber))
        {
            var part = new ExamPart
            {
                ExamId = exam.Id,
                PartNumber = pDto.PartNumber,
                Title = $"Part {pDto.PartNumber}",
                DisplayOrder = partOrder++
            };
            await _partRepo.InsertAsync(part);
            await CurrentUnitOfWork.SaveChangesAsync();

            // Standalone questions (Part 5)
            foreach (var qDto in pDto.StandaloneQuestions.OrderBy(q => q.QuestionNumber))
            {
                await InsertQuestionWithOptionsAsync(exam.Id, part.Id, null, string.Empty, qDto);
            }

            // Groups (Part 6 & Part 7)
            foreach (var gDto in pDto.Groups.OrderBy(g => g.GroupOrder))
            {
                var grp = new QuestionGroup
                {
                    ExamPartId = part.Id,
                    GroupCode = gDto.GroupCode,
                    Instruction = gDto.Instruction,
                    GroupOrder = gDto.GroupOrder
                };
                await _groupRepo.InsertAsync(grp);
                await CurrentUnitOfWork.SaveChangesAsync();

                var passageTexts = new List<string>();
                foreach (var passDto in gDto.Passages.OrderBy(p => p.PassageOrder))
                {
                    var passage = new Passage
                    {
                        QuestionGroupId = grp.Id,
                        PassageOrder = passDto.PassageOrder,
                        PassageType = passDto.PassageType,
                        ContentHtml = passDto.ContentHtml,
                        ContentPlainText = passDto.ContentPlainText
                    };
                    await _passageRepo.InsertAsync(passage);
                    await CurrentUnitOfWork.SaveChangesAsync();

                    passageTexts.Add(passDto.ContentPlainText ?? string.Empty);

                    foreach (var imgDto in passDto.Images.OrderBy(i => i.DisplayOrder))
                    {
                        var destPath = Path.Combine(finalImgFolder, imgDto.FileName);
                        if (File.Exists(imgDto.TempDiskPath))
                        {
                            File.Copy(imgDto.TempDiskPath, destPath, overwrite: true);
                        }
                        await _imageRepo.InsertAsync(new PassageImage
                        {
                            PassageId = passage.Id,
                            ImageUrl = $"/uploads/exams/{exam.Id}/{imgDto.FileName}",
                            DisplayOrder = imgDto.DisplayOrder
                        });
                    }
                }

                var combinedContext = string.Join("\n", passageTexts);
                foreach (var qDto in gDto.Questions.OrderBy(q => q.QuestionNumber))
                {
                    await InsertQuestionWithOptionsAsync(exam.Id, part.Id, grp.Id, combinedContext, qDto);
                }
            }
        }

        await CurrentUnitOfWork.SaveChangesAsync();
        return exam.Id;
    }

    private async Task InsertQuestionWithOptionsAsync(
        int examId,
        int partId,
        int? groupId,
        string passageContext,
        ParsedQuestionDto qDto)
    {
        var question = new Question
        {
            ExamId = examId,
            ExamPartId = partId,
            QuestionGroupId = groupId,
            QuestionNumber = qDto.QuestionNumber,
            Content = qDto.Content ?? string.Empty,
            Hint = qDto.Hint,
            AllowShuffleQuestion = qDto.ShuffleQ == 1,
            AllowShuffleAnswers = qDto.ShuffleA == 1,
            ContentHash = DocxExamParser.ComputeQuestionContentHash(
                qDto.PartNumber, qDto.Content, passageContext,
                qDto.OptionA, qDto.OptionB, qDto.OptionC, qDto.OptionD)
        };
        await _questionRepo.InsertAsync(question);
        await CurrentUnitOfWork.SaveChangesAsync();

        var options = new[]
        {
            ("A", qDto.OptionA),
            ("B", qDto.OptionB),
            ("C", qDto.OptionC),
            ("D", qDto.OptionD)
        };
        foreach (var (lbl, txt) in options)
        {
            await _optionRepo.InsertAsync(new QuestionOption
            {
                QuestionId = question.Id,
                OptionLabel = lbl,
                Content = txt,
                IsCorrect = string.Equals(qDto.CorrectAnswer, lbl, StringComparison.OrdinalIgnoreCase)
            });
        }
    }

    public async Task<ExamPreviewDto> GetPreviewAsync(int examId)
    {
        var exam = await _examRepo.GetAll()
            .Include(e => e.Attempts)
            .Include(e => e.PublishedQuestions)
            .FirstOrDefaultAsync(e => e.Id == examId);

        if (exam == null)
        {
            throw new UserFriendlyException("Không tìm thấy đề thi.");
        }

        var parts = await _partRepo.GetAll()
            .Where(p => p.ExamId == examId)
            .Include(p => p.Groups).ThenInclude(g => g.Passages).ThenInclude(pa => pa.Images)
            .Include(p => p.Questions).ThenInclude(q => q.Options)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync();

        var pubMap = exam.PublishedQuestions.ToDictionary(pq => pq.OriginalQuestionId, pq => pq.DisplayQuestionNumber);

        PreviewQuestionDto MapQ(Question q, byte partNum)
        {
            var opts = q.Options.ToDictionary(o => o.OptionLabel, o => o);
            var correct = q.Options.FirstOrDefault(o => o.IsCorrect)?.OptionLabel ?? "A";
            return new PreviewQuestionDto
            {
                Id = q.Id,
                PartNumber = partNum,
                QuestionNumber = q.QuestionNumber,
                PublishedDisplayNumber = pubMap.TryGetValue(q.Id, out var dn) ? dn : null,
                Content = q.Content,
                OptionA = opts.TryGetValue("A", out var a) ? a.Content : "",
                OptionB = opts.TryGetValue("B", out var b) ? b.Content : "",
                OptionC = opts.TryGetValue("C", out var c) ? c.Content : "",
                OptionD = opts.TryGetValue("D", out var d) ? d.Content : "",
                CorrectAnswer = correct,
                Hint = q.Hint,
                AllowShuffleQuestion = q.AllowShuffleQuestion,
                AllowShuffleAnswers = q.AllowShuffleAnswers
            };
        }

        return new ExamPreviewDto
        {
            Id = exam.Id,
            Title = exam.Title,
            DurationMinutes = exam.DurationMinutes,
            TotalQuestions = exam.TotalQuestions,
            Status = exam.Status,
            AttemptCount = exam.Attempts.Count,
            CanEdit = exam.Attempts.Count == 0 && exam.Status == ExamStatus.Draft,
            Parts = parts.Select(p => new PreviewPartDto
            {
                Id = p.Id,
                PartNumber = p.PartNumber,
                Title = p.Title,
                StandaloneQuestions = p.Questions
                    .Where(q => q.QuestionGroupId == null)
                    .OrderBy(q => q.QuestionNumber)
                    .Select(q => MapQ(q, p.PartNumber))
                    .ToList(),
                Groups = p.Groups.OrderBy(g => g.GroupOrder).Select(g => new PreviewGroupDto
                {
                    Id = g.Id,
                    GroupCode = g.GroupCode,
                    Instruction = g.Instruction,
                    GroupOrder = g.GroupOrder,
                    Passages = g.Passages.OrderBy(pa => pa.PassageOrder).Select(pa => new PreviewPassageDto
                    {
                        Id = pa.Id,
                        PassageOrder = pa.PassageOrder,
                        PassageType = pa.PassageType,
                        ContentHtml = pa.ContentHtml,
                        ImageUrls = pa.Images.OrderBy(i => i.DisplayOrder).Select(i => i.ImageUrl).ToList()
                    }).ToList(),
                    Questions = p.Questions
                        .Where(q => q.QuestionGroupId == g.Id)
                        .OrderBy(q => q.QuestionNumber)
                        .Select(q => MapQ(q, p.PartNumber))
                        .ToList()
                }).ToList()
            }).ToList()
        };
    }

    public async Task UpdateExamMetaAsync(UpdateExamMetaInput input)
    {
        var exam = await _examRepo.GetAll()
            .Include(e => e.Attempts)
            .FirstOrDefaultAsync(e => e.Id == input.ExamId);

        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
        if (exam.Attempts.Any()) throw new UserFriendlyException("Đề thi đã có sinh viên làm bài, không được phép chỉnh sửa.");
        if (exam.Status == ExamStatus.Published) throw new UserFriendlyException("Đề thi đã xuất bản, không thể sửa thông tin gốc.");
        if (string.IsNullOrWhiteSpace(input.Title)) throw new UserFriendlyException("Tên đề thi không được để trống.");
        if (input.DurationMinutes <= 0) throw new UserFriendlyException("Thời gian làm bài phải lớn hơn 0.");

        exam.Title = input.Title.Trim();
        exam.DurationMinutes = input.DurationMinutes;
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    public async Task UpdateQuestionAsync(UpdateQuestionInput input)
    {
        var exam = await _examRepo.GetAll()
            .Include(e => e.Attempts)
            .FirstOrDefaultAsync(e => e.Id == input.ExamId);

        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
        if (exam.Attempts.Any()) throw new UserFriendlyException("Đề thi đã có sinh viên làm bài, không được phép chỉnh sửa.");
        if (exam.Status == ExamStatus.Published) throw new UserFriendlyException("Đề thi đã xuất bản, không được chỉnh sửa câu hỏi gốc.");

        var question = await _questionRepo.GetAll()
            .Include(q => q.ExamPart)
            .Include(q => q.Options)
            .Include(q => q.QuestionGroup).ThenInclude(g => g.Passages)
            .FirstOrDefaultAsync(q => q.Id == input.QuestionId && q.ExamId == input.ExamId);

        if (question == null) throw new UserFriendlyException("Không tìm thấy câu hỏi.");

        var partNum = question.ExamPart.PartNumber;
        if ((partNum == 5 || partNum == 7) && string.IsNullOrWhiteSpace(input.Content))
            throw new UserFriendlyException($"Câu {question.QuestionNumber} (Part {partNum}) không được để trống nội dung câu hỏi.");

        if (string.IsNullOrWhiteSpace(input.OptionA) || string.IsNullOrWhiteSpace(input.OptionB) ||
            string.IsNullOrWhiteSpace(input.OptionC) || string.IsNullOrWhiteSpace(input.OptionD))
            throw new UserFriendlyException("Phải nhập đầy đủ cả 4 đáp án A, B, C, D.");

        var ans = input.CorrectAnswer?.Trim().ToUpperInvariant();
        if (ans != "A" && ans != "B" && ans != "C" && ans != "D")
            throw new UserFriendlyException("Đáp án đúng phải là A, B, C hoặc D.");

        if (string.IsNullOrWhiteSpace(input.Hint))
            throw new UserFriendlyException("Gợi ý câu trả lời không được để trống.");

        if ((partNum == 6 || partNum == 7) && input.AllowShuffleQuestion)
            throw new UserFriendlyException($"Part {partNum} không được phép bật hoán vị vị trí câu hỏi.");

        var probe = new ParsedQuestionDto
        {
            OptionA = input.OptionA,
            OptionB = input.OptionB,
            OptionC = input.OptionC,
            OptionD = input.OptionD
        };
        if (partNum == 7 && DocxExamParser.IsPositionInsertionQuestion(probe) && input.AllowShuffleAnswers)
            throw new UserFriendlyException("Câu chèn vị trí [1], [2], [3], [4] không được phép hoán vị đáp án.");

        var passageCtx = question.QuestionGroup == null
            ? string.Empty
            : string.Join("\n", question.QuestionGroup.Passages.Select(p => p.ContentPlainText ?? string.Empty));

        var newHash = DocxExamParser.ComputeQuestionContentHash(
            partNum, input.Content, passageCtx, input.OptionA, input.OptionB, input.OptionC, input.OptionD);

        var dup = await _questionRepo.GetAll()
            .FirstOrDefaultAsync(q => q.ExamId == input.ExamId && q.Id != question.Id && q.ContentHash == newHash);
        if (dup != null)
            throw new UserFriendlyException($"Nội dung câu hỏi bị trùng với Câu {dup.QuestionNumber}.");

        question.Content = input.Content?.Trim() ?? string.Empty;
        question.Hint = input.Hint.Trim();
        question.AllowShuffleQuestion = input.AllowShuffleQuestion;
        question.AllowShuffleAnswers = input.AllowShuffleAnswers;
        question.ContentHash = newHash;

        // First clear IsCorrect to avoid unique filtered index conflict during update
        foreach (var opt in question.Options)
        {
            opt.IsCorrect = false;
        }
        await CurrentUnitOfWork.SaveChangesAsync();

        var values = new Dictionary<string, string>
        {
            ["A"] = input.OptionA.Trim(),
            ["B"] = input.OptionB.Trim(),
            ["C"] = input.OptionC.Trim(),
            ["D"] = input.OptionD.Trim()
        };
        foreach (var opt in question.Options)
        {
            opt.Content = values[opt.OptionLabel];
            opt.IsCorrect = opt.OptionLabel == ans;
        }

        await CurrentUnitOfWork.SaveChangesAsync();
    }

    public async Task DeleteExamAsync(int examId)
    {
        var exam = await _examRepo.GetAll()
            .Include(e => e.Attempts)
            .FirstOrDefaultAsync(e => e.Id == examId);

        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
        if (exam.Attempts.Any()) throw new UserFriendlyException("Đề thi đã có sinh viên làm bài, không được phép xóa.");
        if (exam.Status == ExamStatus.Published) throw new UserFriendlyException("Chỉ được xóa đề thi ở trạng thái Nháp (trước khi xuất bản).");

        await _examRepo.DeleteAsync(exam);
        await CurrentUnitOfWork.SaveChangesAsync();
    }

    [UnitOfWork]
    public virtual async Task PublishExamAsync(int examId)
    {
        var exam = await _examRepo.GetAll()
            .Include(e => e.PublishedQuestions)
            .FirstOrDefaultAsync(e => e.Id == examId);

        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");
        if (exam.Status == ExamStatus.Published) throw new UserFriendlyException("Đề thi này đã được xuất bản trước đó.");

        var allQuestions = await _questionRepo.GetAll()
            .Where(q => q.ExamId == examId)
            .Include(q => q.ExamPart)
            .Include(q => q.Options)
            .OrderBy(q => q.QuestionNumber)
            .ToListAsync();

        if (allQuestions.Count != 100)
            throw new UserFriendlyException($"Đề thi phải đủ 100 câu trước khi xuất bản (hiện có {allQuestions.Count} câu).");

        // Build fixed shuffled snapshot preserving original question & option mappings
        var snapshot = ExamShuffleService.BuildPublishedSnapshot(examId, allQuestions);

        foreach (var pubQ in snapshot)
        {
            await _pubQuestionRepo.InsertAsync(pubQ);
        }

        exam.Status = ExamStatus.Published;
        exam.PublishedAtUtc = DateTime.UtcNow;
        exam.PublishedByUserId = AbpSession.UserId;

        await CurrentUnitOfWork.SaveChangesAsync();
    }

    public async Task<ExamStatisticsDto> GetStatisticsAsync(int examId)
    {
        var exam = await _examRepo.FirstOrDefaultAsync(examId);
        if (exam == null) throw new UserFriendlyException("Không tìm thấy đề thi.");

        // Auto-finalize expired in-progress attempts before reporting stats
        var nowUtc = DateTime.UtcNow;
        var expiredAttempts = await _attemptRepo.GetAll()
            .Where(a => a.ExamId == examId && a.Status == AttemptStatus.InProgress && a.ExpiresAtUtc <= nowUtc)
            .Include(a => a.Answers).ThenInclude(ans => ans.SelectedPublishedOption)
            .ToListAsync();

        foreach (var exp in expiredAttempts)
        {
            GradeAttemptEntity(exp, exam.TotalQuestions, AttemptStatus.AutoSubmitted, exp.ExpiresAtUtc);
        }
        if (expiredAttempts.Any())
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        var completedAttempts = await _attemptRepo.GetAll()
            .Where(a => a.ExamId == examId && a.Status != AttemptStatus.InProgress)
            .Include(a => a.StudentUser)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .ToListAsync();

        var attemptIds = completedAttempts.Select(a => a.Id).ToList();
        var topWrong = new List<TopWrongQuestionDto>();

        if (attemptIds.Any())
        {
            var originalQuestions = await _questionRepo.GetAll()
                .Where(q => q.ExamId == examId)
                .Include(q => q.ExamPart)
                .ToListAsync();

            var allAnswers = await _answerRepo.GetAll()
                .Where(a => attemptIds.Contains(a.ExamAttemptId))
                .ToListAsync();

            var answersByOrigQ = allAnswers
                .GroupBy(a => a.OriginalQuestionId)
                .ToDictionary(g => g.Key, g => g.ToList());

            int totalCompleted = completedAttempts.Count;

            topWrong = originalQuestions.Select(oq =>
            {
                answersByOrigQ.TryGetValue(oq.Id, out var qAns);
                qAns ??= new List<ExamAttemptAnswer>();

                int wrongCount = qAns.Count(a => a.SelectedPublishedOptionId.HasValue && a.IsCorrect == false);
                int answeredCount = qAns.Count(a => a.SelectedPublishedOptionId.HasValue);
                int skippedCount = totalCompleted - answeredCount;
                if (skippedCount < 0) skippedCount = 0;

                var snippet = string.IsNullOrWhiteSpace(oq.Content)
                    ? $"(Part {oq.ExamPart.PartNumber} — Điền chỗ trống câu {oq.QuestionNumber})"
                    : (oq.Content.Length > 110 ? oq.Content.Substring(0, 110) + "..." : oq.Content);

                return new TopWrongQuestionDto
                {
                    OriginalQuestionId = oq.Id,
                    PartNumber = oq.ExamPart.PartNumber,
                    OriginalQuestionNumber = oq.QuestionNumber,
                    ContentSnippet = snippet,
                    TotalAttempts = totalCompleted,
                    WrongCount = wrongCount,
                    WrongRatePercent = totalCompleted > 0 ? Math.Round(100m * wrongCount / totalCompleted, 1) : 0,
                    SkippedCount = skippedCount,
                    SkippedRatePercent = totalCompleted > 0 ? Math.Round(100m * skippedCount / totalCompleted, 1) : 0
                };
            })
            .OrderByDescending(x => x.WrongCount)
            .ThenByDescending(x => x.WrongRatePercent)
            .ThenBy(x => x.OriginalQuestionNumber)
            .Take(10)
            .Select((x, idx) => { x.Rank = idx + 1; return x; })
            .ToList();
        }

        return new ExamStatisticsDto
        {
            ExamId = exam.Id,
            ExamTitle = exam.Title,
            Status = exam.Status,
            TotalAttempts = completedAttempts.Count,
            SubmittedAttempts = completedAttempts.Count(a => a.Status == AttemptStatus.Submitted),
            AutoSubmittedAttempts = completedAttempts.Count(a => a.Status == AttemptStatus.AutoSubmitted),
            AverageScore = completedAttempts.Any() ? Math.Round(completedAttempts.Average(a => a.Score), 2) : 0,
            HighestScore = completedAttempts.Any() ? completedAttempts.Max(a => a.Score) : 0,
            LowestScore = completedAttempts.Any() ? completedAttempts.Min(a => a.Score) : 0,
            AverageSkipped = completedAttempts.Any() ? Math.Round((decimal)completedAttempts.Average(a => a.SkippedCount), 1) : 0,
            TopWrongQuestions = topWrong,
            RecentAttempts = completedAttempts.Take(20).Select(a => new StudentAttemptSummaryDto
            {
                AttemptId = a.Id,
                StudentCode = a.StudentUser?.StudentCode ?? a.StudentUser?.UserName,
                StudentName = $"{a.StudentUser?.Surname} {a.StudentUser?.Name}".Trim(),
                StartedAtUtc = a.StartedAtUtc,
                SubmittedAtUtc = a.SubmittedAtUtc,
                Status = a.Status,
                CorrectCount = a.CorrectCount,
                WrongCount = a.WrongCount,
                SkippedCount = a.SkippedCount,
                Score = a.Score
            }).ToList()
        };
    }

    public async Task<List<StudentAccountDto>> GetStudentsAsync()
    {
        var studentRole = await _roleManager.FindByNameAsync(StaticRoleNames.Tenants.Student);
        if (studentRole == null) return new List<StudentAccountDto>();

        var users = await UserManager.Users
            .Where(u => u.Roles.Any(r => r.RoleId == studentRole.Id))
            .OrderBy(u => u.UserName)
            .ToListAsync();

        var attemptCounts = await _attemptRepo.GetAll()
            .Where(a => a.Status != AttemptStatus.InProgress)
            .GroupBy(a => a.StudentUserId)
            .Select(g => new { StudentUserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StudentUserId, x => x.Count);

        return users.Select(u => new StudentAccountDto
        {
            Id = u.Id,
            StudentCode = u.StudentCode ?? u.UserName,
            FullName = $"{u.Surname} {u.Name}".Trim(),
            EmailAddress = u.EmailAddress,
            IsActive = u.IsActive,
            AttemptCount = attemptCounts.TryGetValue(u.Id, out var c) ? c : 0
        }).ToList();
    }

    public async Task<StudentAccountDto> CreateStudentAsync(CreateStudentAccountInput input)
    {
        var code = input.StudentCode?.Trim();
        if (string.IsNullOrWhiteSpace(code) || code.Length < 10)
            throw new UserFriendlyException("Mã số sinh viên (MSSV) phải có tối thiểu 10 ký tự.");
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Surname))
            throw new UserFriendlyException("Vui lòng nhập đầy đủ Họ và Tên sinh viên.");
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length < 4)
            throw new UserFriendlyException("Mật khẩu sinh viên phải tối thiểu 4 ký tự.");

        var exists = await UserManager.FindByNameAsync(code);
        if (exists != null)
            throw new UserFriendlyException($"MSSV {code} đã tồn tại trong hệ thống.");

        var user = new User
        {
            TenantId = AbpSession.TenantId,
            UserName = code,
            StudentCode = code,
            Name = input.Name.Trim(),
            Surname = input.Surname.Trim(),
            EmailAddress = $"{code}@student.toeic.edu.vn",
            IsActive = true,
            IsEmailConfirmed = true
        };
        user.SetNormalizedNames();

        CheckErrors(await UserManager.CreateAsync(user, input.Password));
        CheckErrors(await UserManager.AddToRoleAsync(user, StaticRoleNames.Tenants.Student));
        await CurrentUnitOfWork.SaveChangesAsync();

        return new StudentAccountDto
        {
            Id = user.Id,
            StudentCode = user.StudentCode,
            FullName = $"{user.Surname} {user.Name}".Trim(),
            EmailAddress = user.EmailAddress,
            IsActive = user.IsActive,
            AttemptCount = 0
        };
    }

    internal static void GradeAttemptEntity(ExamAttempt attempt, int totalQuestions, AttemptStatus finalStatus, DateTime submittedAtUtc)
    {
        int correct = 0;
        int wrong = 0;
        foreach (var ans in attempt.Answers)
        {
            if (ans.SelectedPublishedOptionId.HasValue && ans.SelectedPublishedOption != null)
            {
                ans.IsCorrect = ans.SelectedPublishedOption.IsCorrect;
                if (ans.IsCorrect == true) correct++;
                else wrong++;
            }
            else
            {
                ans.IsCorrect = null;
            }
        }
        attempt.TotalQuestions = totalQuestions;
        attempt.CorrectCount = correct;
        attempt.WrongCount = wrong;
        attempt.SkippedCount = Math.Max(0, totalQuestions - correct - wrong);
        attempt.Score = correct; // Raw score out of 100 (NOT converted to TOEIC 495 scale)
        attempt.Status = finalStatus;
        attempt.SubmittedAtUtc = submittedAtUtc;
    }

    private static DocxImportResultDto BuildDraftResponse(ExamDraftEntry entry, List<ImportValidationErrorDto> errors)
    {
        return new DocxImportResultDto
        {
            Success = false,
            DraftToken = entry.DraftToken,
            SourceFileName = entry.ParsedExam.SourceFileName,
            Title = entry.ParsedExam.Title,
            DurationMinutes = entry.ParsedExam.DurationMinutes,
            QuestionCount = CountQuestions(entry.ParsedExam),
            Errors = errors,
            EditableQuestions = GetAllQuestions(entry.ParsedExam).OrderBy(q => q.QuestionNumber).ThenBy(q => q.TempIndex).ToList()
        };
    }

    private static List<ParsedQuestionDto> GetAllQuestions(ParsedExamDto parsed)
    {
        var list = new List<ParsedQuestionDto>();
        foreach (var p in parsed.Parts)
        {
            list.AddRange(p.StandaloneQuestions);
            foreach (var g in p.Groups)
            {
                list.AddRange(g.Questions);
            }
        }
        return list;
    }

    private static int CountQuestions(ParsedExamDto parsed) => GetAllQuestions(parsed).Count;

    private static void TryDeleteFolder(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch { }
    }
}
