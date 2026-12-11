using OptiScanner.Mobile.Models;

namespace OptiScanner.Mobile.Services
{
    /// <summary>
    /// Gönderime hazır (Solved) optik formları seçili kurum ve öğrenci numarasıyla API'ye ileten
    /// ve başarılı kayıtları yerel kuyruktan temizleyen servis sözleşmesi.
    /// </summary>
    public interface IOmrSyncService
    {
        Task<OmrBatchSyncResult> SyncReadyScansAsync(
            int institutionId,
            CancellationToken cancellationToken = default);
    }
}
