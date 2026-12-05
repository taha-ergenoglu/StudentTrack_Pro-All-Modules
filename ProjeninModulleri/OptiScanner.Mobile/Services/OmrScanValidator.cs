using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    /// <summary>
    /// Optik form verilerinin manuel düzenleme sonrası normalizasyon ve doğrulama kurallarını
    /// tek merkezde (SRP / DRY) yöneten yardımcı sınıf.
    /// </summary>
    public static class OmrScanValidator
    {
        public static string NormalizeStudentNo(string? rawStudentNo)
        {
            return rawStudentNo?.Trim() ?? string.Empty;
        }

        public static string NormalizeBooklet(string? rawBooklet)
        {
            string normalized = rawBooklet?.Trim().ToUpperInvariant() ?? string.Empty;
            return normalized is "A" or "B" ? normalized : "?";
        }

        public static string NormalizeAnswers(string? rawAnswers)
        {
            if (string.IsNullOrWhiteSpace(rawAnswers))
                return string.Empty;

            Span<char> buffer = rawAnswers.Length <= 256
                ? stackalloc char[rawAnswers.Length]
                : new char[rawAnswers.Length];

            int count = 0;
            foreach (char ch in rawAnswers)
            {
                if (char.IsWhiteSpace(ch))
                    continue;

                buffer[count++] = char.ToUpperInvariant(ch);
            }

            return new string(buffer[..count]);
        }

        public static bool TryFindInvalidAnswerChar(string normalizedAnswers, out char invalidChar)
        {
            foreach (char ch in normalizedAnswers)
            {
                if (ch is not ('A' or 'B' or 'C' or 'D' or 'E' or '_' or '?'))
                {
                    invalidChar = ch;
                    return true;
                }
            }

            invalidChar = default;
            return false;
        }

        public static List<string> BuildValidationWarnings(PendingOpticalScan scan)
        {
            ArgumentNullException.ThrowIfNull(scan);

            var warnings = new List<string>(3);

            if (scan.InvalidStudentNo)
                warnings.Add("Öğrenci numarası 5 haneli rakam olmalıdır.");

            if (scan.InvalidBooklet)
                warnings.Add("Kitapçık türü (A veya B) seçilmelidir.");

            if (string.IsNullOrWhiteSpace(scan.Answers))
                warnings.Add("Cevap dizisi boş olamaz.");
            else if (scan.UnresolvedQuestionCount > 0)
                warnings.Add($"Cevaplarda {scan.UnresolvedQuestionCount} adet şüpheli ('?') işaretleme bulunuyor.");

            return warnings;
        }
    }
}
