using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    /// <summary>
    /// Gönderime hazır (Solved) optik formları öğrenci eşleştirmesi yaparak API'ye ileten
    /// ve başarılı kayıtları yerel kuyruktan temizleyen servis sözleşmesi.
    /// </summary>
    public interface IOmrSyncService
    {
        Task<OmrBatchSyncResult> SyncReadyScansAsync(
            IReadOnlyDictionary<string, int> studentIdByStudentNo,
            CancellationToken cancellationToken = default);
    }
}
