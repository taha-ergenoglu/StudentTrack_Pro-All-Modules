using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Services
{
    public interface IExamEvaluationAndIrtService
    {
        Task<ExamEvaluationResponseDto?> EvaluateExamAsync(int examId, CancellationToken ct = default);
        Task<ExamEvaluationResponseDto?> CalibrateExamIrtAsync(int examId, CancellationToken ct = default);
    }
}
