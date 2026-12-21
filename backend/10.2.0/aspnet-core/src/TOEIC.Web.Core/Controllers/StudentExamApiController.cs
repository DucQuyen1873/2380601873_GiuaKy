using Abp.UI;
using Abp.Web.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using TOEIC.Exams;
using TOEIC.Exams.Dto;

namespace TOEIC.Controllers
{
    [Route("api/student")]
    [ApiController]
    [IgnoreAntiforgeryToken]
    [DontWrapResult]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class StudentExamApiController : TOEICControllerBase
    {
        private readonly IStudentExamAppService _studentExamService;

        public StudentExamApiController(IStudentExamAppService studentExamService)
        {
            _studentExamService = studentExamService;
        }

        [HttpGet("exams")]
        public async Task<IActionResult> GetPublishedExams()
        {
            var result = await _studentExamService.GetPublishedExamsAsync();
            return Ok(result);
        }

        [HttpPost("exams/{examId:int}/start")]
        public async Task<IActionResult> StartOrResumeAttempt(int examId)
        {
            try
            {
                var paper = await _studentExamService.StartOrResumeAttemptAsync(examId);
                return Ok(paper);
            }
            catch (UserFriendlyException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPost("attempts/{attemptId:long}/answers")]
        public async Task<IActionResult> SaveAnswers(long attemptId, [FromBody] SaveStudentAnswersInput input)
        {
            try
            {
                input.AttemptId = attemptId;
                var res = await _studentExamService.SaveAnswersAsync(input);
                return Ok(res);
            }
            catch (UserFriendlyException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPost("attempts/{attemptId:long}/submit")]
        public async Task<IActionResult> SubmitAttempt(long attemptId, [FromBody] SubmitAttemptInput input)
        {
            try
            {
                if (input == null)
                {
                    input = new SubmitAttemptInput();
                }
                input.AttemptId = attemptId;
                var res = await _studentExamService.SubmitAttemptAsync(input);
                return Ok(res);
            }
            catch (UserFriendlyException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("attempts/{attemptId:long}/result")]
        public async Task<IActionResult> GetResult(long attemptId)
        {
            try
            {
                var res = await _studentExamService.GetAttemptResultAsync(attemptId);
                return Ok(res);
            }
            catch (UserFriendlyException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("attempts/history")]
        public async Task<IActionResult> GetHistory()
        {
            var res = await _studentExamService.GetAttemptHistoryAsync();
            return Ok(res);
        }
    }
}
