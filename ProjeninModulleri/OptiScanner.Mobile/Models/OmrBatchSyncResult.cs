namespace OptiScanner.Mobile.Models
{
    /// <summary>
    /// Çözülmüş (Solved) optik formların toplu API gönderimi ve yerel kuyruk temizliği sonucunu temsil eder.
    /// </summary>
    public sealed class OmrBatchSyncResult
    {
        public int TotalReadyCount { get; init; }
        public int SentCount { get; init; }
        public int MissingStudentCount { get; init; }
        public int FailedApiOrNetworkCount { get; init; }
        public string? LastErrorMessage { get; init; }
        public string SummaryMessage { get; init; } = string.Empty;
    }
}
