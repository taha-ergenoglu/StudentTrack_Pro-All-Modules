using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    /// <summary>
    /// Yerel kuyrukta gönderime hazır (ScanStatus.Solved) durumdaki optik formları
    /// seçili kurumdaki öğrenci numaralarıyla eşleştirerek API'ye gönderen ve
    /// yalnızca başarıyla iletilen formları yerel depolamadan silen servis.
    /// </summary>
    public sealed class OmrSyncService : IOmrSyncService
    {
        private readonly PendingScanStore _scanStore;
        private readonly IStudentTrackingApiService _apiService;
        private readonly SemaphoreSlim _syncLock = new(1, 1);

        public OmrSyncService(PendingScanStore scanStore, IStudentTrackingApiService apiService)
        {
            ArgumentNullException.ThrowIfNull(scanStore);
            ArgumentNullException.ThrowIfNull(apiService);

            _scanStore = scanStore;
            _apiService = apiService;
        }

        public async Task<OmrBatchSyncResult> SyncReadyScansAsync(
            IReadOnlyDictionary<string, int> studentIdByStudentNo,
            CancellationToken cancellationToken = default)
        {
            await _syncLock.WaitAsync(cancellationToken);
            try
            {
                List<PendingOpticalScan> readyScans = await _scanStore.GetReadyToSyncAsync();
                int totalReadyCount = readyScans.Count;

                if (totalReadyCount == 0)
                {
                    return new OmrBatchSyncResult
                    {
                        TotalReadyCount = 0,
                        SentCount = 0,
                        MissingStudentCount = 0,
                        FailedApiOrNetworkCount = 0,
                        LastErrorMessage = null,
                        SummaryMessage = "Gönderime hazır optik form bulunmuyor."
                    };
                }

                int sentCount = 0;
                int missingStudentCount = 0;
                int failedApiOrNetworkCount = 0;
                string? lastErrorMessage = null;

                foreach (PendingOpticalScan scan in readyScans)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string? studentNo = scan.StudentNo?.Trim();
                    if (studentIdByStudentNo is null
                        || string.IsNullOrEmpty(studentNo)
                        || !studentIdByStudentNo.TryGetValue(studentNo, out int studentId)
                        || studentId <= 0)
                    {
                        missingStudentCount++;
                        continue;
                    }

                    var dto = new OmrFormCreateDto
                    {
                        ExamId = scan.ExamId,
                        StudentId = studentId,
                        BookletType = string.IsNullOrWhiteSpace(scan.BookletType) ? "A" : scan.BookletType.Trim(),
                        MarkedAnswer = scan.Answers ?? string.Empty
                    };

                    bool isSuccess;
                    string? errorMessage;

                    try
                    {
                        (isSuccess, errorMessage) = await _apiService.SubmitOmrFormAsync(dto, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        isSuccess = false;
                        errorMessage = ex.Message;
                    }

                    if (isSuccess)
                    {
                        await _scanStore.DeleteAsync(scan.Id);
                        sentCount++;
                    }
                    else
                    {
                        failedApiOrNetworkCount++;
                        lastErrorMessage = string.IsNullOrWhiteSpace(errorMessage)
                            ? "Sunucuya gönderim sırasında bilinmeyen bir hata oluştu."
                            : errorMessage;
                    }
                }

                string summaryMessage = BuildSummaryMessage(
                    totalReadyCount,
                    sentCount,
                    missingStudentCount,
                    failedApiOrNetworkCount,
                    lastErrorMessage);

                return new OmrBatchSyncResult
                {
                    TotalReadyCount = totalReadyCount,
                    SentCount = sentCount,
                    MissingStudentCount = missingStudentCount,
                    FailedApiOrNetworkCount = failedApiOrNetworkCount,
                    LastErrorMessage = lastErrorMessage,
                    SummaryMessage = summaryMessage
                };
            }
            finally
            {
                _syncLock.Release();
            }
        }

        private static string BuildSummaryMessage(
            int totalReadyCount,
            int sentCount,
            int missingStudentCount,
            int failedApiOrNetworkCount,
            string? lastErrorMessage)
        {
            if (totalReadyCount == 0)
            {
                return "Gönderime hazır optik form bulunmuyor.";
            }

            if (missingStudentCount == 0 && failedApiOrNetworkCount == 0)
            {
                return $"{sentCount} form başarıyla gönderildi.";
            }

            string prefix = sentCount > 0
                ? $"{sentCount} form başarıyla gönderildi, "
                : "Hiçbir form gönderilemedi; ";

            string remainingPart;
            if (missingStudentCount > 0 && failedApiOrNetworkCount > 0)
            {
                remainingPart = $"{missingStudentCount} form öğrenci bulunamadığı ve {failedApiOrNetworkCount} form sunucu/ağ hatası nedeniyle kuyrukta kaldı.";
            }
            else if (missingStudentCount > 0)
            {
                remainingPart = $"{missingStudentCount} form öğrenci bulunamadığı için kuyrukta kaldı.";
            }
            else
            {
                remainingPart = $"{failedApiOrNetworkCount} form sunucu/ağ hatası nedeniyle kuyrukta kaldı.";
            }

            if (failedApiOrNetworkCount > 0 && !string.IsNullOrWhiteSpace(lastErrorMessage))
            {
                return $"{prefix}{remainingPart} (Son hata: {lastErrorMessage})";
            }

            return $"{prefix}{remainingPart}";
        }
    }
}
