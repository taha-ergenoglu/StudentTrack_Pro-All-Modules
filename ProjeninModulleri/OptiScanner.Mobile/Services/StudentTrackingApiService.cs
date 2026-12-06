using System.Net.Http.Json;
using System.Net.Security;
using System.Text.Json;
using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    public sealed class StudentTrackingApiService : IStudentTrackingApiService
    {
        private readonly HttpClient _httpClient;
        private readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public StudentTrackingApiService()
        {
            string baseUrl = DeviceInfo.Current.Platform == DevicePlatform.Android
                ? "https://10.0.2.2:7242/"
                : "https://localhost:7242/";

            var handler = CreateHttpMessageHandler();
            _httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri(baseUrl),
                Timeout = TimeSpan.FromSeconds(15)
            };
        }

        public async Task<List<Institution>> GetInstitutionsAsync(CancellationToken cancellationToken = default)
        {
            using var response = await _httpClient.GetAsync("api/Institution", cancellationToken);
            response.EnsureSuccessStatusCode();

            var items = await response.Content.ReadFromJsonAsync<List<Institution>>(_jsonOptions, cancellationToken)
                        ?? new List<Institution>();

            foreach (var item in items)
            {
                item.Name ??= string.Empty;
            }

            return items;
        }

        public async Task<List<ExamItem>> GetExamsAsync(CancellationToken cancellationToken = default)
        {
            using var response = await _httpClient.GetAsync("api/Exam", cancellationToken);
            response.EnsureSuccessStatusCode();

            var items = await response.Content.ReadFromJsonAsync<List<ExamItem>>(_jsonOptions, cancellationToken)
                        ?? new List<ExamItem>();

            foreach (var item in items)
            {
                item.Name ??= string.Empty;
            }

            return items;
        }

        public async Task<List<StudentItem>> GetStudentsByInstitutionAsync(int institutionId, CancellationToken cancellationToken = default)
        {
            if (institutionId <= 0)
            {
                return new List<StudentItem>();
            }

            using var response = await _httpClient.GetAsync($"api/Student/institution/{institutionId}", cancellationToken);
            response.EnsureSuccessStatusCode();

            var items = await response.Content.ReadFromJsonAsync<List<StudentItem>>(_jsonOptions, cancellationToken)
                        ?? new List<StudentItem>();

            foreach (var item in items)
            {
                item.StudentNo ??= string.Empty;
                item.NameSurname ??= string.Empty;
            }

            return items;
        }

        public async Task<(bool IsSuccess, string? ErrorMessage)> SubmitOmrFormAsync(
            OmrFormCreateDto dto,
            CancellationToken cancellationToken = default)
        {
            if (dto is null)
            {
                return (false, "Gönderilecek optik form verisi boş.");
            }

            if (dto.ExamId <= 0 || dto.StudentId <= 0)
            {
                return (false, "Geçersiz sınav veya öğrenci kimliği.");
            }

            try
            {
                using var response = await _httpClient.PostAsJsonAsync("api/OMRForm", dto, _jsonOptions, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                string message = string.IsNullOrWhiteSpace(errorBody)
                    ? $"Sunucu hatası ({(int)response.StatusCode} {response.ReasonPhrase})."
                    : errorBody.Trim();

                return (false, message);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return (false, "Sunucu yanıt vermedi (istek zaman aşımına uğradı).");
            }
            catch (OperationCanceledException)
            {
                return (false, "Gönderim işlemi iptal edildi.");
            }
            catch (HttpRequestException ex)
            {
                return (false, $"Sunucuya bağlanılamadı: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (false, $"Optik form gönderilirken hata oluştu: {ex.Message}");
            }
        }

        private static HttpMessageHandler CreateHttpMessageHandler()
        {
            var handler = new HttpClientHandler();
#if DEBUG
            handler.ServerCertificateCustomValidationCallback = static (message, cert, _, sslPolicyErrors) =>
            {
                if (sslPolicyErrors == SslPolicyErrors.None)
                {
                    return true;
                }

                string? host = message?.RequestUri?.Host;
                if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(host, "10.0.2.2", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (cert is not null && string.Equals(cert.Issuer, "CN=localhost", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                return false;
            };
#endif
            return handler;
        }
    }
}
