using OptiScanner.Mobile.Models;
using System.Text.Json;

namespace OptiScanner.Mobile.Services
{
    /// <summary>
    /// Optik tarama sonuçlarını cihazın yerel depolama alanında (JSON dosyası + JPEG görselleri)
    /// kalıcı ve iş parçacığı güvenli (thread-safe) şekilde saklayan depolama servisi.
    /// </summary>
    public class PendingScanStore
    {
        private readonly string _folderPath;
        private readonly string _jsonPath;
        private readonly SemaphoreSlim _fileLock = new(1, 1);

        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true
        };

        public PendingScanStore()
        {
            _folderPath = Path.Combine(FileSystem.AppDataDirectory, "PendingScans");
            Directory.CreateDirectory(_folderPath);
            _jsonPath = Path.Combine(_folderPath, "pending_scans.json");
        }

        // Kilit (_fileLock) bu yardımcı metodu çağıran public metotlarda alınır.
        private async Task<List<PendingOpticalScan>> ReadAllInternalAsync()
        {
            if (!File.Exists(_jsonPath))
                return new List<PendingOpticalScan>();

            string fileContent = await File.ReadAllTextAsync(_jsonPath);
            if (string.IsNullOrWhiteSpace(fileContent))
                return new List<PendingOpticalScan>();

            try
            {
                return JsonSerializer.Deserialize<List<PendingOpticalScan>>(fileContent, _jsonOptions)
                       ?? new List<PendingOpticalScan>();
            }
            catch (JsonException)
            {
                // Bozuk JSON dosyasının uygulamayı çökertmesini önlemek için yedeğini alıp temiz liste döndürür.
                string backupPath = $"{_jsonPath}.corrupt_{DateTime.Now:yyyyMMddHHmmss}.bak";
                File.Move(_jsonPath, backupPath, overwrite: true);
                return new List<PendingOpticalScan>();
            }
        }

        // Yazma sırasında uygulama kapanırsa ana dosyanın bozulmaması için önce geçici dosyaya yazar.
        private async Task WriteAllInternalAsync(List<PendingOpticalScan> scans)
        {
            string json = JsonSerializer.Serialize(scans, _jsonOptions);
            string tempPath = $"{_jsonPath}.tmp";

            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, _jsonPath, overwrite: true);
        }

        public static bool NeedsManualReview(OmrScanResult? scanResult)
        {
            if (scanResult is null)
                return true;

            string? studentNo = scanResult.ReadStudentNo;
            string? booklet = scanResult.ReadBooklet;
            string? answers = scanResult.ReadAnswers;

            bool invalidStudentNo = string.IsNullOrWhiteSpace(studentNo)
                                    || studentNo.Length != 5
                                    || !studentNo.All(char.IsDigit);

            bool invalidBooklet = booklet != "A" && booklet != "B";
            bool invalidAnswers = string.IsNullOrWhiteSpace(answers) || answers.Contains('?');

            return invalidStudentNo || invalidBooklet || invalidAnswers || scanResult.SuspiciousCount > 0;
        }

        public async Task<PendingOpticalScan> SaveFromScanResultAsync(OmrScanResult scanResult, int examId)
        {
            ArgumentNullException.ThrowIfNull(scanResult);

            var record = new PendingOpticalScan
            {
                ExamId = examId,
                StudentNo = scanResult.ReadStudentNo ?? string.Empty,
                BookletType = string.IsNullOrWhiteSpace(scanResult.ReadBooklet) ? "?" : scanResult.ReadBooklet,
                Answers = scanResult.ReadAnswers ?? string.Empty,
                Warnings = scanResult.Warnings != null ? new List<string>(scanResult.Warnings) : new List<string>(),
                SuspiciousCount = scanResult.SuspiciousCount,
                SituationStatus = NeedsManualReview(scanResult) ? ScanStatus.Pending : ScanStatus.Solved
            };

            if (scanResult.AnnotatedImageBytes is { Length: > 0 })
            {
                string imagePath = Path.Combine(_folderPath, $"{record.Id}.jpg");
                await File.WriteAllBytesAsync(imagePath, scanResult.AnnotatedImageBytes);
                record.AnnotatedImagePath = imagePath;
            }

            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                list.Add(record);
                await WriteAllInternalAsync(list);
            }
            finally
            {
                _fileLock.Release();
            }

            return record;
        }

        public async Task<List<PendingOpticalScan>> GetPendingAsync()
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                return list
                    .Where(x => x.SituationStatus == ScanStatus.Pending)
                    .OrderByDescending(x => x.ScanDate)
                    .ToList();
            }
            finally
            {
                _fileLock.Release();
            }
        }

        public async Task<List<PendingOpticalScan>> GetReadyToSyncAsync()
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                return list
                    .Where(x => x.SituationStatus == ScanStatus.Solved)
                    .OrderBy(x => x.ScanDate)
                    .ToList();
            }
            finally
            {
                _fileLock.Release();
            }
        }

        public async Task<PendingOpticalScan?> GetByIdAsync(Guid id)
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                return list.FirstOrDefault(x => x.Id == id);
            }
            finally
            {
                _fileLock.Release();
            }
        }

        public async Task UpdateAsync(PendingOpticalScan updated)
        {
            ArgumentNullException.ThrowIfNull(updated);

            if (updated.SituationStatus != ScanStatus.Sync)
            {
                updated.SuspiciousCount = updated.UnresolvedQuestionCount;
                updated.SituationStatus = updated.CanBeApproved ? ScanStatus.Solved : ScanStatus.Pending;
            }

            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                int index = list.FindIndex(x => x.Id == updated.Id);

                if (index != -1)
                {
                    list[index] = updated;
                    await WriteAllInternalAsync(list);
                }
            }
            finally
            {
                _fileLock.Release();
            }
        }

        public async Task DeleteAsync(Guid id)
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                PendingOpticalScan? target = list.FirstOrDefault(x => x.Id == id);

                if (target is not null)
                {
                    if (!string.IsNullOrEmpty(target.AnnotatedImagePath) && File.Exists(target.AnnotatedImagePath))
                    {
                        File.Delete(target.AnnotatedImagePath);
                    }

                    list.Remove(target);
                    await WriteAllInternalAsync(list);
                }
            }
            finally
            {
                _fileLock.Release();
            }
        }
    }
}