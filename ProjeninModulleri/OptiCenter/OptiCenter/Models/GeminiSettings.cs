namespace OptiCenter.Models
{
    public sealed class GeminiSettings
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Model { get; set; } = "gemini-3.5-flash-lite";
        public double Temperature { get; set; } = 0.3;
        public int MaxOutputTokens { get; set; } = 2048;
    }
}
