using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OptiCenter.Models;

namespace OptiCenter.Services
{
    public sealed class GeminiSettingsStore
    {
        private const string DefaultModel = "gemini-3.5-flash-lite";

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public string SettingsFilePath { get; }

        public GeminiSettingsStore()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            SettingsFilePath = Path.Combine(localAppData, "OptiCenter", "gemini_settings.json");
        }

        public GeminiSettingsStore(string settingsFilePath)
        {
            if (string.IsNullOrWhiteSpace(settingsFilePath))
            {
                throw new ArgumentException("Ayar dosya yolu boş olamaz.", nameof(settingsFilePath));
            }

            SettingsFilePath = settingsFilePath;
        }

        public GeminiSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsFilePath))
                {
                    return new GeminiSettings();
                }

                string json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new GeminiSettings();
                }

                GeminiSettings? loaded = JsonSerializer.Deserialize<GeminiSettings>(json, SerializerOptions);
                if (loaded is null)
                {
                    return new GeminiSettings();
                }

                return Normalize(loaded);
            }
            catch
            {
                return new GeminiSettings();
            }
        }

        public async Task SaveAsync(GeminiSettings settings, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(settings);

            GeminiSettings normalized = Normalize(settings);

            string? directory = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempFilePath = $"{SettingsFilePath}.{Guid.NewGuid():N}.tmp";
            string json = JsonSerializer.Serialize(normalized, SerializerOptions);

            try
            {
                await File.WriteAllTextAsync(tempFilePath, json, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
                File.Move(tempFilePath, SettingsFilePath, overwrite: true);
            }
            catch
            {
                TryDeleteTempFile(tempFilePath);
                throw;
            }
        }

        public static string ResolveEffectiveApiKey(GeminiSettings? settings)
        {
            if (settings is not null && !string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                return settings.ApiKey.Trim();
            }

            string? envApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            return string.IsNullOrWhiteSpace(envApiKey) ? string.Empty : envApiKey.Trim();
        }

        private static GeminiSettings Normalize(GeminiSettings source)
        {
            string model = string.IsNullOrWhiteSpace(source.Model) ? DefaultModel : source.Model.Trim();
            if (model.StartsWith("gemini-2.5-", StringComparison.OrdinalIgnoreCase))
            {
                model = DefaultModel;
            }

            return new GeminiSettings
            {
                ApiKey = source.ApiKey?.Trim() ?? string.Empty,
                Model = model,
                Temperature = double.IsNaN(source.Temperature) || double.IsInfinity(source.Temperature)
                    ? 0.3
                    : Math.Clamp(source.Temperature, 0.0, 2.0),
                MaxOutputTokens = source.MaxOutputTokens > 0 ? source.MaxOutputTokens : 2048
            };
        }

        private static void TryDeleteTempFile(string tempFilePath)
        {
            try
            {
                if (File.Exists(tempFilePath))
                {
                    File.Delete(tempFilePath);
                }
            }
            catch
            {
                // Geçici dosya temizlenemezse ana hatayı gölgeleme.
            }
        }
    }
}
