namespace OptiCenter.Models
{
    public sealed class AiGenerationResult
    {
        public bool IsSuccess { get; init; }
        public string Text { get; init; } = string.Empty;
        public string? ErrorMessage { get; init; }
        public string ModelUsed { get; init; } = string.Empty;

        public static AiGenerationResult Success(string text, string modelUsed) =>
            new() { IsSuccess = true, Text = text, ModelUsed = modelUsed };

        public static AiGenerationResult Failure(string errorMessage, string modelUsed = "") =>
            new() { IsSuccess = false, ErrorMessage = errorMessage, ModelUsed = modelUsed };
    }
}
