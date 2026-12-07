using Microsoft.AspNetCore.Mvc;
using StudentTrackingPro.API.Services;

namespace StudentTrackingPro.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AnalysisController : ControllerBase
    {
        private readonly IExamEvaluationAndIrtService _evaluationAndIrtService;

        public AnalysisController(IExamEvaluationAndIrtService evaluationAndIrtService)
        {
            _evaluationAndIrtService = evaluationAndIrtService;
        }

        // GET: api/Analysis/exam/{examId}/evaluate
        [HttpGet("exam/{examId:int}/evaluate")]
        public async Task<IActionResult> EvaluateExam(int examId, CancellationToken ct)
        {
            if (examId <= 0)
            {
                return NotFound("Geçerli bir sınav kimliği bulunamadı.");
            }

            var result = await _evaluationAndIrtService.EvaluateExamAsync(examId, ct);
            if (result == null)
            {
                return NotFound($"ID={examId} olan sınav bulunamadı.");
            }

            return Ok(result);
        }

        // POST: api/Analysis/exam/{examId}/calibrate-irt
        [HttpPost("exam/{examId:int}/calibrate-irt")]
        public async Task<IActionResult> CalibrateExamIrt(int examId, CancellationToken ct)
        {
            if (examId <= 0)
            {
                return NotFound("Geçerli bir sınav kimliği bulunamadı.");
            }

            var result = await _evaluationAndIrtService.CalibrateExamIrtAsync(examId, ct);
            if (result == null)
            {
                return NotFound($"ID={examId} olan sınav bulunamadı.");
            }

            return Ok(result);
        }
    }
}
