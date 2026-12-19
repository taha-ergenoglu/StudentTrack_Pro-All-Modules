using System.Security.Cryptography;

namespace StudentTrackingPro.API.Services
{
    /// <summary>
    /// Kurum geçici şifresi üretimi ve şifre hash'leme yardımcısı.
    /// Harici paket gerektirmez; PBKDF2-SHA256 + rastgele tuz kullanır.
    /// </summary>
    public static class InstitutionPasswordService
    {
        // Karışıklık yaratan karakterler (0, O, 1, I) kasıtlı olarak çıkarılmıştır.
        private const string TemporaryPasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int TemporaryPasswordLength = 8;

        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 120_000;

        public static string GenerateTemporaryPassword()
        {
            Span<char> chars = stackalloc char[TemporaryPasswordLength];
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = TemporaryPasswordAlphabet[RandomNumberGenerator.GetInt32(TemporaryPasswordAlphabet.Length)];
            }

            return new string(chars);
        }

        // Çıktı biçimi: PBKDF2-SHA256.{iterasyon}.{tuz(Base64)}.{hash(Base64)}
        public static string HashPassword(string password)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

            return $"PBKDF2-SHA256.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }
    }
}
