using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using OptiCenter.Models;

namespace OptiCenter.Services
{
    public sealed class GeminiAnalysisService : IGeminiAnalysisService
    {
        private const string DefaultModel = "gemini-3.5-flash-lite";
        private const string BaseModelsUrl = "https://generativelanguage.googleapis.com/v1beta/models/";
        private const string ConnectionTestPrompt =
            "Bağlantı testi: Yalnızca 'OptiCenter - Google Gemini API bağlantısı başarılı.' cümlesiyle Türkçe yanıt ver.";

        private static readonly JsonSerializerOptions RequestJsonOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly HttpClient _httpClient;
        private readonly GeminiSettingsStore _settingsStore;

        public GeminiAnalysisService(GeminiSettingsStore settingsStore)
            : this(new HttpClient { Timeout = TimeSpan.FromSeconds(60) }, settingsStore)
        {
        }

        public GeminiAnalysisService(HttpClient httpClient, GeminiSettingsStore settingsStore)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        }

        public async Task<AiGenerationResult> GenerateAnalysisAsync(
            string userPrompt,
            string? systemInstruction = null,
            GeminiSettings? overrideSettings = null,
            CancellationToken cancellationToken = default)
        {
            GeminiSettings effectiveSettings = overrideSettings ?? _settingsStore.Load();
            string model = NormalizeModelName(effectiveSettings.Model);

            if (string.IsNullOrWhiteSpace(userPrompt))
            {
                return AiGenerationResult.Failure("Gönderilecek istem (prompt) metni boş olamaz.", model);
            }

            string apiKey = GeminiSettingsStore.ResolveEffectiveApiKey(effectiveSettings);
            if (string.IsNullOrWhiteSpace(apiKey) && overrideSettings is not null)
            {
                // Override ayarlarda anahtar boş bırakıldıysa kayıtlı ayarlardaki anahtarı da kontrol et.
                apiKey = GeminiSettingsStore.ResolveEffectiveApiKey(_settingsStore.Load());
            }

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return AiGenerationResult.Failure(
                    "Google Gemini API anahtarı bulunamadı. Lütfen ayarlardan geçerli bir API anahtarı girin veya GEMINI_API_KEY ortam değişkenini tanımlayın.",
                    model);
            }

            double temperature = double.IsNaN(effectiveSettings.Temperature) || double.IsInfinity(effectiveSettings.Temperature)
                ? 0.3
                : Math.Clamp(effectiveSettings.Temperature, 0.0, 2.0);
            int maxOutputTokens = effectiveSettings.MaxOutputTokens > 0
                ? effectiveSettings.MaxOutputTokens
                : 2048;

            string endpoint = $"{BaseModelsUrl}{Uri.EscapeDataString(model)}:generateContent";
            GeminiGenerateContentRequest payload = BuildRequestPayload(
                userPrompt,
                systemInstruction,
                temperature,
                maxOutputTokens);

            string requestJson = JsonSerializer.Serialize(payload, RequestJsonOptions);

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                request.Headers.Add("x-goog-api-key", apiKey);
                request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                using HttpResponseMessage response = await _httpClient
                    .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                    .ConfigureAwait(false);

                string responseBody = await response.Content
                    .ReadAsStringAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    string errorMessage = BuildHttpErrorMessage(response.StatusCode, responseBody, model);
                    return AiGenerationResult.Failure(errorMessage, model);
                }

                return ParseGenerateContentResponse(responseBody, model);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return AiGenerationResult.Failure(
                    "Google Gemini API isteği zaman aşımına uğradı. Lütfen internet bağlantınızı kontrol edip tekrar deneyin.",
                    model);
            }
            catch (OperationCanceledException)
            {
                return AiGenerationResult.Failure("Google Gemini API isteği iptal edildi.", model);
            }
            catch (HttpRequestException ex)
            {
                return AiGenerationResult.Failure(
                    $"Google Gemini sunucusuna bağlanılamadı (Ağ hatası): {ex.Message}",
                    model);
            }
            catch (Exception ex)
            {
                return AiGenerationResult.Failure(
                    $"Google Gemini API çağrısı sırasında beklenmeyen bir hata oluştu: {ex.Message}",
                    model);
            }
        }

        public Task<AiGenerationResult> TestConnectionAsync(
            GeminiSettings? overrideSettings = null,
            CancellationToken cancellationToken = default)
        {
            return GenerateAnalysisAsync(
                userPrompt: ConnectionTestPrompt,
                systemInstruction: null,
                overrideSettings: overrideSettings,
                cancellationToken: cancellationToken);
        }

        private static string NormalizeModelName(string? rawModel)
        {
            if (string.IsNullOrWhiteSpace(rawModel))
            {
                return DefaultModel;
            }

            string trimmed = rawModel.Trim();
            if (trimmed.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring("models/".Length).Trim();
            }

            return string.IsNullOrWhiteSpace(trimmed) ? DefaultModel : trimmed;
        }

        private static GeminiGenerateContentRequest BuildRequestPayload(
            string userPrompt,
            string? systemInstruction,
            double temperature,
            int maxOutputTokens)
        {
            GeminiContent? systemContent = string.IsNullOrWhiteSpace(systemInstruction)
                ? null
                : new GeminiContent
                {
                    Parts = new List<GeminiPart>
                    {
                        new() { Text = systemInstruction.Trim() }
                    }
                };

            return new GeminiGenerateContentRequest
            {
                SystemInstruction = systemContent,
                Contents = new List<GeminiContent>
                {
                    new()
                    {
                        Role = "user",
                        Parts = new List<GeminiPart>
                        {
                            new() { Text = userPrompt }
                        }
                    }
                },
                GenerationConfig = new GeminiGenerationConfig
                {
                    Temperature = temperature,
                    MaxOutputTokens = maxOutputTokens
                }
            };
        }

        private static AiGenerationResult ParseGenerateContentResponse(string responseBody, string model)
        {
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                return AiGenerationResult.Failure("Google Gemini API boş yanıt döndürdü.", model);
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(responseBody);
                JsonElement root = doc.RootElement;

                if (root.TryGetProperty("promptFeedback", out JsonElement promptFeedback) &&
                    promptFeedback.ValueKind == JsonValueKind.Object &&
                    promptFeedback.TryGetProperty("blockReason", out JsonElement blockReasonElement) &&
                    blockReasonElement.ValueKind == JsonValueKind.String)
                {
                    string? blockReason = blockReasonElement.GetString();
                    if (!string.IsNullOrWhiteSpace(blockReason))
                    {
                        return AiGenerationResult.Failure(
                            $"İstem güvenlik politikaları nedeniyle engellendi (Engelleme nedeni: {blockReason}).",
                            model);
                    }
                }

                if (!root.TryGetProperty("candidates", out JsonElement candidates) ||
                    candidates.ValueKind != JsonValueKind.Array ||
                    candidates.GetArrayLength() == 0)
                {
                    return AiGenerationResult.Failure(
                        "Google Gemini API geçerli bir yanıt adayı (candidate) üretmedi.",
                        model);
                }

                JsonElement firstCandidate = candidates[0];
                string? finishReason = null;
                if (firstCandidate.TryGetProperty("finishReason", out JsonElement finishReasonElement) &&
                    finishReasonElement.ValueKind == JsonValueKind.String)
                {
                    finishReason = finishReasonElement.GetString();
                }

                var sb = new StringBuilder();
                if (firstCandidate.TryGetProperty("content", out JsonElement content) &&
                    content.ValueKind == JsonValueKind.Object &&
                    content.TryGetProperty("parts", out JsonElement parts) &&
                    parts.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement part in parts.EnumerateArray())
                    {
                        if (part.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        if (part.TryGetProperty("thought", out JsonElement thoughtElement) &&
                            thoughtElement.ValueKind == JsonValueKind.True)
                        {
                            continue;
                        }

                        if (part.TryGetProperty("text", out JsonElement textElement) &&
                            textElement.ValueKind == JsonValueKind.String)
                        {
                            string? textChunk = textElement.GetString();
                            if (!string.IsNullOrEmpty(textChunk))
                            {
                                sb.Append(textChunk);
                            }
                        }
                    }
                }

                string combinedText = sb.ToString().Trim();
                if (string.IsNullOrWhiteSpace(combinedText))
                {
                    string reasonSuffix = string.IsNullOrWhiteSpace(finishReason)
                        ? string.Empty
                        : $" (Sonlanma nedeni: {finishReason})";
                    return AiGenerationResult.Failure(
                        $"Google Gemini modeli metin içeren bir yanıt üretmedi{reasonSuffix}.",
                        model);
                }

                return AiGenerationResult.Success(combinedText, model);
            }
            catch (JsonException ex)
            {
                return AiGenerationResult.Failure(
                    $"Google Gemini API yanıtı ayrıştırılamadı (Geçersiz JSON): {ex.Message}",
                    model);
            }
        }

        private static string BuildHttpErrorMessage(HttpStatusCode statusCode, string responseBody, string model)
        {
            string? apiDetail = ExtractApiErrorMessage(responseBody);
            string detailSuffix = string.IsNullOrWhiteSpace(apiDetail) ? string.Empty : $" Detay: {apiDetail}";
            int code = (int)statusCode;

            return statusCode switch
            {
                HttpStatusCode.BadRequest =>
                    $"Geçersiz istek veya API anahtarı hatası (HTTP 400). Lütfen API anahtarınızı ve parametreleri kontrol edin.{detailSuffix}",
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    $"API anahtarı geçersiz veya yetkisiz erişim (HTTP {code}). Lütfen Google AI Studio API anahtarınızı doğrulayın.{detailSuffix}",
                HttpStatusCode.NotFound =>
                    $"Seçilen model ('{model}') bulunamadı veya bu API sürümünde desteklenmiyor (HTTP 404).{detailSuffix}",
                HttpStatusCode.TooManyRequests =>
                    $"Google Gemini API kota veya istek hızı limiti aşıldı (HTTP 429). Lütfen biraz bekleyip tekrar deneyin.{detailSuffix}",
                HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout =>
                    $"Google Gemini servisinde geçici bir sunucu hatası oluştu (HTTP {code}). Lütfen daha sonra tekrar deneyin.{detailSuffix}",
                _ =>
                    $"Google Gemini API isteği başarısız oldu (HTTP {code}).{detailSuffix}"
            };
        }

        private static string? ExtractApiErrorMessage(string? responseBody)
        {
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                return null;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(responseBody);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("error", out JsonElement errorElement) &&
                    errorElement.ValueKind == JsonValueKind.Object &&
                    errorElement.TryGetProperty("message", out JsonElement messageElement) &&
                    messageElement.ValueKind == JsonValueKind.String)
                {
                    return messageElement.GetString()?.Trim();
                }
            }
            catch
            {
                // JSON değilse ham metni zorlama.
            }

            return null;
        }

        private sealed class GeminiGenerateContentRequest
        {
            [JsonPropertyName("system_instruction")]
            public GeminiContent? SystemInstruction { get; init; }

            [JsonPropertyName("contents")]
            public List<GeminiContent> Contents { get; init; } = new();

            [JsonPropertyName("generationConfig")]
            public GeminiGenerationConfig? GenerationConfig { get; init; }
        }

        private sealed class GeminiContent
        {
            [JsonPropertyName("role")]
            public string? Role { get; init; }

            [JsonPropertyName("parts")]
            public List<GeminiPart> Parts { get; init; } = new();
        }

        private sealed class GeminiPart
        {
            [JsonPropertyName("text")]
            public string Text { get; init; } = string.Empty;
        }

        private sealed class GeminiGenerationConfig
        {
            [JsonPropertyName("temperature")]
            public double Temperature { get; init; }

            [JsonPropertyName("maxOutputTokens")]
            public int MaxOutputTokens { get; init; }
        }
    }
}
