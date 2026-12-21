using Abp.AspNetCore.Mvc.Authorization;
using Abp.UI;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TOEIC.Authorization;
using TOEIC.Controllers;
using TOEIC.Exams;
using TOEIC.Exams.Dto;

namespace TOEIC.Web.Controllers;

[AbpMvcAuthorize(PermissionNames.Pages_Exams)]
public class ExamsController : TOEICControllerBase
{
    private readonly IExamAppService _examAppService;
    private readonly IWebHostEnvironment _env;

    public ExamsController(IExamAppService examAppService, IWebHostEnvironment env)
    {
        _examAppService = examAppService;
        _env = env;
    }

    public async Task<ActionResult> Index(string search = null, ExamStatus? status = null)
    {
        ViewBag.Search = search;
        ViewBag.Status = status;
        var model = await _examAppService.GetDashboardAsync(search, status);
        return View(model);
    }

    [HttpGet]
    public ActionResult Import(string draftToken = null)
    {
        if (!string.IsNullOrWhiteSpace(draftToken))
        {
            try
            {
                var draft = _examAppService.GetDraftStatus(draftToken);
                return View(draft);
            }
            catch (UserFriendlyException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }
        }
        return View(model: null);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> UploadDocx(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn file đề thi định dạng .docx.";
            return RedirectToAction(nameof(Import));
        }

        if (!Path.GetExtension(file.FileName).Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Hệ thống chỉ hỗ trợ định dạng Microsoft Word (.docx).";
            return RedirectToAction(nameof(Import));
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        ms.Position = 0;

        var result = await _examAppService.ImportDocxAsync(ms, file.FileName, _env.WebRootPath);
        if (result.Success && result.ExamId.HasValue)
        {
            TempData["SuccessMessage"] = $"Import thành công đề thi \"{result.Title}\" ({result.QuestionCount} câu hỏi) vào CSDL!";
            return RedirectToAction(nameof(Preview), new { id = result.ExamId.Value });
        }

        return View("Import", result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult FixDraftQuestion(FixDraftQuestionInput input)
    {
        try
        {
            var result = _examAppService.FixDraftQuestion(input);
            ViewBag.InfoMessage = $"Đã cập nhật tạm Câu {input.QuestionNumber}. Còn {result.Errors.Count} lỗi cần xử lý.";
            return View("Import", result);
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Import));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> CommitDraft(string draftToken)
    {
        try
        {
            var result = await _examAppService.CommitDraftAsync(draftToken, _env.WebRootPath);
            if (result.Success && result.ExamId.HasValue)
            {
                TempData["SuccessMessage"] = $"Kiểm tra hợp lệ 100%! Đã lưu đề thi \"{result.Title}\" vào CSDL trong 1 transaction.";
                return RedirectToAction(nameof(Preview), new { id = result.ExamId.Value });
            }
            return View("Import", result);
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Import));
        }
    }

    [HttpGet]
    public async Task<ActionResult> Preview(int id)
    {
        try
        {
            var model = await _examAppService.GetPreviewAsync(id);
            return View(model);
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> UpdateExamMeta(UpdateExamMetaInput input)
    {
        try
        {
            await _examAppService.UpdateExamMetaAsync(input);
            TempData["SuccessMessage"] = "Đã cập nhật thông tin đề thi.";
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Preview), new { id = input.ExamId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> UpdateQuestion(UpdateQuestionInput input)
    {
        try
        {
            await _examAppService.UpdateQuestionAsync(input);
            return Json(new { success = true, message = "Đã lưu chỉnh sửa câu hỏi thành công!" });
        }
        catch (UserFriendlyException ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Publish(int id)
    {
        try
        {
            await _examAppService.PublishExamAsync(id);
            TempData["SuccessMessage"] = "Đã xuất bản đề thi và lưu cố định bản hoán vị! Sinh viên đã có thể thấy và dự thi trên ứng dụng di động.";
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Delete(int id)
    {
        try
        {
            await _examAppService.DeleteExamAsync(id);
            TempData["SuccessMessage"] = "Đã xóa đề thi nháp thành công.";
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<ActionResult> Statistics(int? id = null)
    {
        var dashboard = await _examAppService.GetDashboardAsync();
        ViewBag.AllExams = dashboard.Exams;

        var targetId = id ?? dashboard.Exams.FirstOrDefault(e => e.Status == ExamStatus.Published)?.Id
            ?? dashboard.Exams.FirstOrDefault()?.Id;

        if (!targetId.HasValue)
        {
            return View(model: null);
        }

        var stats = await _examAppService.GetStatisticsAsync(targetId.Value);
        return View(stats);
    }

    [HttpGet]
    public async Task<ActionResult> Students()
    {
        var students = await _examAppService.GetStudentsAsync();
        return View(students);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> CreateStudent(CreateStudentAccountInput input)
    {
        try
        {
            var created = await _examAppService.CreateStudentAsync(input);
            TempData["SuccessMessage"] = $"Đã tạo tài khoản sinh viên {created.StudentCode} ({created.FullName}).";
        }
        catch (UserFriendlyException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
        }
        return RedirectToAction(nameof(Students));
    }
}
