using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile
{
    public partial class MainPage : ContentPage
    {
        private const int DefaultQuestionCount = 160;

        private readonly PendingScanStore _scanStore;
        private readonly OmrImageProcessor _omrProcessor = new();
        private PendingOpticalScan? _lastScan;
        private bool _isProcessing;

        public MainPage(PendingScanStore scanStore)
        {
            InitializeComponent();
            _scanStore = scanStore;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();

            try
            {
                await RefreshQueueCountsAsync();

                if (_lastScan is not null)
                {
                    _lastScan = await _scanStore.GetByIdAsync(_lastScan.Id);
                    if (_lastScan is not null)
                    {
                        DisplayScanOnForm(_lastScan);
                    }
                    else
                    {
                        ResetScanForm();
                    }
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Kuyruk Hatası", $"Yerel kuyruk bilgisi okunamadı: {ex.Message}", "Tamam");
            }
        }

        private async Task RefreshQueueCountsAsync()
        {
            List<PendingOpticalScan> pendingList = await _scanStore.GetPendingAsync();
            List<PendingOpticalScan> readyList = await _scanStore.GetReadyToSyncAsync();

            LblPendingCount.Text = $"Askıda: {pendingList.Count}";
            LblReadyCount.Text = $"Gönderime Hazır: {readyList.Count}";
        }

        private async Task SaveAndShowResultAsync(OmrScanResult? scanResult, int examId)
        {
            if (examId <= 0 || scanResult is null)
            {
                await DisplayAlert("Uyarı", "Geçersiz okuma işlemi.", "Tamam");
                return;
            }

            _lastScan = await _scanStore.SaveFromScanResultAsync(scanResult, examId);
            DisplayScanOnForm(_lastScan);
            await RefreshQueueCountsAsync();
        }

        private void DisplayScanOnForm(PendingOpticalScan scan)
        {
            EntStudentNo.Text = scan.StudentNo;
            PckBooklet.SelectedItem = scan.BookletType is "A" or "B" ? scan.BookletType : null;
            EdtMarkedAnswers.Text = scan.Answers;

            if (scan.SituationStatus == ScanStatus.Pending)
            {
                LblLastScanStatus.Text = "Durum: Manuel kontrol gerekiyor (Askıda)";
                LblLastScanStatus.TextColor = Color.FromArgb("#FFAB91");

                List<string> messages = scan.Warnings.Count > 0
                    ? scan.Warnings
                    : BuildValidationMessages(scan);

                LblWarningText.Text = string.Join(Environment.NewLine, messages);
                BrdWarning.IsVisible = messages.Count > 0;
            }
            else
            {
                LblLastScanStatus.Text = "Durum: Okuma başarılı — Gönderime hazır";
                LblLastScanStatus.TextColor = Color.FromArgb("#A5D6A7");
                LblWarningText.Text = string.Empty;
                BrdWarning.IsVisible = false;
            }
        }

        private void ResetScanForm()
        {
            EntStudentNo.Text = string.Empty;
            PckBooklet.SelectedItem = null;
            EdtMarkedAnswers.Text = string.Empty;
            LblLastScanStatus.Text = "Durum: Bekleniyor";
            LblLastScanStatus.TextColor = Color.FromArgb("#90CAF9");
            LblWarningText.Text = string.Empty;
            BrdWarning.IsVisible = false;
        }

        private static List<string> BuildValidationMessages(PendingOpticalScan scan)
        {
            var messages = new List<string>();

            if (scan.InvalidStudentNo)
                messages.Add("Öğrenci numarası 5 haneli rakam olmalıdır.");

            if (scan.InvalidBooklet)
                messages.Add("Kitapçık türü (A veya B) seçilmelidir.");

            if (string.IsNullOrWhiteSpace(scan.Answers))
                messages.Add("Cevap dizisi boş olamaz.");
            else if (scan.UnresolvedQuestionCount > 0)
                messages.Add($"Cevaplarda {scan.UnresolvedQuestionCount} adet şüpheli ('?') işaretleme bulunuyor.");

            return messages;
        }

        private async void BtnRefreshLists_Clicked(object? sender, EventArgs e)
        {
            try
            {
                await RefreshQueueCountsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Yenileme Hatası", ex.Message, "Tamam");
            }
        }

        // 1. KAMERA İLE ÇEK BUTONU
        private async void BtnCapturePhoto_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            ExamItem? selectedExam = await GetSelectedExamOrWarnAsync();
            if (selectedExam is null)
                return;

            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await DisplayAlert("Desteklenmiyor", "Bu cihazda kamera ile fotoğraf çekme desteklenmiyor.", "Tamam");
                return;
            }

            try
            {
                FileResult? photo = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions
                {
                    Title = "Optik Formu Çekin"
                });

                if (photo is null)
                    return;

                await ProcessPhotoAsync(photo, selectedExam);
            }
            catch (PermissionException)
            {
                await DisplayAlert("İzin Gerekli", "Kamera izni verilmedi. Uygulama ayarlarından kamera iznini açın.", "Tamam");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Kamera Hatası", ex.Message, "Tamam");
            }
        }

        // 2. GALERİDEN SEÇ BUTONU
        private async void BtnPickPhoto_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            ExamItem? selectedExam = await GetSelectedExamOrWarnAsync();
            if (selectedExam is null)
                return;

            try
            {
                FileResult? photo = await MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions
                {
                    Title = "Optik Form Görüntüsü Seçin"
                });

                if (photo is null)
                    return;

                await ProcessPhotoAsync(photo, selectedExam);
            }
            catch (PermissionException)
            {
                await DisplayAlert("İzin Gerekli", "Galeri erişim izni verilmedi.", "Tamam");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Galeri Hatası", ex.Message, "Tamam");
            }
        }

        // 3. SİMÜLASYON (TEST FORMU) BUTONU
        private async void BtnSimulateSheet_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            int examId = TryGetSelectedExam()?.Id ?? 1;

            _isProcessing = true;
            LblImageStatus.Text = "Test optik formu üretiliyor ve işleniyor...";

            try
            {
                OmrScanResult scanResult = new()
                {
                    ReadStudentNo = "10001",
                    ReadBooklet = "A",
                    ReadAnswers = "ABCD?ACDE_",
                    SuspiciousCount = 1,
                    Warnings = new List<string> { "Soru 5: Çift işaretleme tespit edildi." },
                    AnnotatedImageBytes = Array.Empty<byte>()
                };

                UpdatePreviewImage(scanResult.AnnotatedImageBytes);
                LblImageStatus.Text = "Test optik formu işlendi.";

                await SaveAndShowResultAsync(scanResult, examId);
            }
            catch (Exception ex)
            {
                LblImageStatus.Text = "Test formu işlenirken hata oluştu.";
                await DisplayAlert("Simülasyon Hatası", ex.Message, "Tamam");
            }
            finally
            {
                _isProcessing = false;
            }
        }

        // ORTAK GÖRÜNTÜ İŞLEME METODU (Kamera ve Galeri için)
        private async Task ProcessPhotoAsync(FileResult photo, ExamItem selectedExam)
        {
            _isProcessing = true;
            LblImageStatus.Text = "Optik form işleniyor, lütfen bekleyin...";

            int questionCount = selectedExam.NumberOfQuestion > 0
                ? selectedExam.NumberOfQuestion
                : DefaultQuestionCount;

            try
            {
                await using Stream stream = await photo.OpenReadAsync();
                using MemoryStream memoryStream = new();
                await stream.CopyToAsync(memoryStream);
                byte[] imageBytes = memoryStream.ToArray();

                OmrScanResult scanResult = await Task.Run(() =>
                {
                    using MemoryStream processStream = new(imageBytes);
                    return _omrProcessor.ProcessOmrSheet(processStream, questionCount);
                });

                byte[] previewBytes = scanResult.AnnotatedImageBytes is { Length: > 0 }
                    ? scanResult.AnnotatedImageBytes
                    : imageBytes;

                UpdatePreviewImage(previewBytes);
                LblImageStatus.Text = $"İşlendi: {photo.FileName}";

                await SaveAndShowResultAsync(scanResult, selectedExam.Id);
            }
            catch (Exception ex)
            {
                LblImageStatus.Text = "Görüntü işleme başarısız oldu.";
                await DisplayAlert("İşleme Hatası", ex.Message, "Tamam");
            }
            finally
            {
                _isProcessing = false;
            }
        }

        private void UpdatePreviewImage(byte[]? imageBytes)
        {
            ImgPreview.Source = imageBytes is { Length: > 0 }
                ? ImageSource.FromStream(() => new MemoryStream(imageBytes))
                : null;
        }

        private ExamItem? TryGetSelectedExam()
        {
            return PckExam.SelectedItem is ExamItem selectedExam && selectedExam.Id > 0
                ? selectedExam
                : null;
        }

        private async Task<ExamItem?> GetSelectedExamOrWarnAsync()
        {
            ExamItem? selectedExam = TryGetSelectedExam();
            if (selectedExam is null)
            {
                await DisplayAlert("Sınav Seçilmedi", "Tarama yapmadan önce lütfen listeden bir sınav seçin.", "Tamam");
            }

            return selectedExam;
        }

        private async void BtnOpenPendingScans_Clicked(object? sender, EventArgs e)
        {
            await DisplayAlert("Bilgi", "Askıdakiler ekranı bir sonraki adımda bağlanacak.", "Tamam");
        }

        private async void BtnSyncReadyScans_Clicked(object? sender, EventArgs e)
        {
            await DisplayAlert("Bilgi", "Toplu gönderim işlemi bir sonraki adımda bağlanacak.", "Tamam");
        }

        private async void BtnSaveOmrToApi_Clicked(object? sender, EventArgs e)
        {
            if (_lastScan is null)
            {
                await DisplayAlert("Uyarı", "Güncellenecek okutulmuş bir optik form bulunmuyor.", "Tamam");
                return;
            }

            string studentNo = EntStudentNo.Text?.Trim() ?? string.Empty;
            string booklet = PckBooklet.SelectedItem as string ?? "?";
            string answers = (EdtMarkedAnswers.Text ?? string.Empty)
                .Replace(" ", string.Empty)
                .Replace("\r", string.Empty)
                .Replace("\n", string.Empty)
                .ToUpperInvariant();

            bool hasInvalidAnswerChar = answers.Any(ch => ch is not ('A' or 'B' or 'C' or 'D' or 'E' or '_' or '?'));
            if (hasInvalidAnswerChar)
            {
                await DisplayAlert(
                    "Geçersiz Karakter",
                    "Cevap dizisinde yalnızca A, B, C, D, E, '_' (boş) ve '?' (şüpheli) karakterleri kullanılabilir.",
                    "Tamam");
                return;
            }

            _lastScan.StudentNo = studentNo;
            _lastScan.BookletType = booklet;
            _lastScan.Answers = answers;
            _lastScan.Warnings = BuildValidationMessages(_lastScan);

            try
            {
                await _scanStore.UpdateAsync(_lastScan);
                DisplayScanOnForm(_lastScan);
                await RefreshQueueCountsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Kayıt Hatası", $"Güncelleme kaydedilemedi: {ex.Message}", "Tamam");
            }
        }
    }
}