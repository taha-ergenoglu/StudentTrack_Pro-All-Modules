using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    public interface IStudentTrackingApiService
    {
        Task<List<Institution>> GetInstitutionsAsync(CancellationToken cancellationToken = default);
        Task<List<ExamItem>> GetExamsAsync(CancellationToken cancellationToken = default);
        Task<List<StudentItem>> GetStudentsByInstitutionAsync(int institutionId, CancellationToken cancellationToken = default);
        Task<(bool IsSuccess, string? ErrorMessage)> SubmitOmrFormAsync(OmrFormCreateDto dto, CancellationToken cancellationToken = default);
    }
}
