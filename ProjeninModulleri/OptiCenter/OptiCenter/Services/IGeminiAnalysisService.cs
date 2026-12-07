using System.Threading;
using System.Threading.Tasks;
using OptiCenter.Models;

namespace OptiCenter.Services
{
    public interface IGeminiAnalysisService
    {
        Task<AiGenerationResult> GenerateAnalysisAsync(
            string userPrompt,
            string? systemInstruction = null,
            GeminiSettings? overrideSettings = null,
            CancellationToken cancellationToken = default);

        Task<AiGenerationResult> TestConnectionAsync(
            GeminiSettings? overrideSettings = null,
            CancellationToken cancellationToken = default);
    }
}
