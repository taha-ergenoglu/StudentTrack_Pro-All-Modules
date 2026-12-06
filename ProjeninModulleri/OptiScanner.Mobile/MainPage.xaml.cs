using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Pages;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile
{
    public partial class MainPage : ContentPage
    {
        private const int DefaultQuestionCount = 160;

        private readonly PendingScanStore _scanStore;
        private readonly IStudentTrackingApiService _apiService;
        private readonly IOmrSyncService _syncService;
        private readonly OmrImageProcessor _omrProcessor = new();
        private readonly Dictionary<string, int> _studentIdByStudentNo = new(StringComparer.OrdinalIgnoreCase);

        private PendingOpticalScan? _lastScan;
        private CancellationTokenSource? _studentLoadCts;
        private int _studentLoadVersion;
        private bool _isInitialListsLoaded;
        private bool _isLoadingLists;
        private bool _suppressInstitutionSelectionChanged;
        private bool _isProcessing;

        public IReadOnlyDictionary<string, int> CurrentStudentMap => _studentIdByStudentNo;

        public MainPage(
            PendingScanStore scanStore,
            IStudentTrackingApiService apiService,
            IOmrSyncService syncService)
        {
            InitializeComponent();
            _scanStore = scanStore;
            _apiService = apiService;
            _syncService = syncService;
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

            if (!_isInitialListsLoaded)
            {
                _isInitialListsLoaded = true;
                await LoadApiListsAsync();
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
                LblLastScanStatus.Text = "Manuel kontrol gerekiyor";
                LblLastScanStatus.TextColor = Color.FromArgb("#8C4A0E");

                List<string> messages = scan.Warnings.Count > 0
                    ? scan.Warnings
                    : OmrScanValidator.BuildValidationWarnings(scan);

                LblWarningText.Text = string.Join(Environment.NewLine, messages);
                BrdWarning.IsVisible = messages.Count > 0;
            }
            else
            {
                LblLastScanStatus.Text = "Doğrulandı — Gönderime hazır";
                LblLastScanStatus.TextColor = Color.FromArgb("#1B5E3F");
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
            LblLastScanStatus.TextColor = Color.FromArgb("#526071");
            LblWarningText.Text = string.Empty;
            BrdWarning.IsVisible = false;
        }

        private async void BtnRefreshLists_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            try
            {
                await RefreshQueueCountsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Kuyruk Hatası", $"Yerel kuyruk bilgisi okunamadı: {ex.Message}", "Tamam");
            }

            await LoadApiListsAsync();
        }

        private async Task LoadApiListsAsync()
        {
            if (_isLoadingLists)
                return;

            _isLoadingLists = true;
            SetListsLoading(true);

            int? previousInstitutionId = (PckInstitution.SelectedItem as Institution)?.Id;
            int? previousExamId = (PckExam.SelectedItem as ExamItem)?.Id;

            try
            {
                Task<List<Institution>> institutionsTask = _apiService.GetInstitutionsAsync();
                Task<List<ExamItem>> examsTask = _apiService.GetExamsAsync();

                try
                {
                    await Task.WhenAll(institutionsTask, examsTask);
                }
                catch
                {
                    // Her bir görevin hata durumu aşağıda ayrı ayrı ele alınır.
                }

                List<string> errorParts = new();
                bool institutionsLoaded = institutionsTask.Status == TaskStatus.RanToCompletion;
                bool examsLoaded = examsTask.Status == TaskStatus.RanToCompletion;

                List<Institution> institutions = institutionsLoaded
                    ? (institutionsTask.Result ?? new List<Institution>())
                    : new List<Institution>();

                List<ExamItem> exams = examsLoaded
                    ? (examsTask.Result ?? new List<ExamItem>())
                    : new List<ExamItem>();

                if (institutionsLoaded)
                {
                    Institution? matchingInstitution = previousInstitutionId is > 0
                        ? institutions.FirstOrDefault(i => i.Id == previousInstitutionId.Value)
                        : null;

                    _suppressInstitutionSelectionChanged = true;
                    try
                    {
                        PckInstitution.ItemsSource = institutions;
                        PckInstitution.SelectedItem = matchingInstitution;
                    }
                    finally
                    {
                        _suppressInstitutionSelectionChanged = false;
                    }

                    if (matchingInstitution is not null)
                    {
                        await LoadStudentsForInstitutionAsync(matchingInstitution, showAlertOnError: false, errorParts);
                    }
                    else
                    {
                        CancelPendingStudentLoad();
                        _studentIdByStudentNo.Clear();

                        if (institutions.Count > 0)
                        {
                            LblInstitutionStudentsStatus.Text = "Kurum seçildiğinde öğrenci listesi yüklenecektir.";
                            LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#526071");
                        }
                        else if (examsLoaded && exams.Count == 0)
                        {
                            LblInstitutionStudentsStatus.Text =
                                "Kurum veya sınav verisi bulunamadı (sunucu kapalıysa kontrol edip yenileyin).";
                            LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#8C4A0E");
                        }
                        else
                        {
                            LblInstitutionStudentsStatus.Text = "Kayıtlı kurum bulunamadı.";
                            LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#526071");
                        }
                    }
                }
                else
                {
                    _ = institutionsTask.Exception;
                    errorParts.Add("kurum listesi");
                    if (_studentIdByStudentNo.Count == 0)
                    {
                        LblInstitutionStudentsStatus.Text = "Sunucuya erişilemediği için kurum listesi yüklenemedi.";
                        LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#8C4A0E");
                    }
                }

                if (examsLoaded)
                {
                    ExamItem? matchingExam = previousExamId is > 0
                        ? exams.FirstOrDefault(e => e.Id == previousExamId.Value)
                        : null;

                    PckExam.ItemsSource = exams;
                    PckExam.SelectedItem = matchingExam;
                }
                else
                {
                    _ = examsTask.Exception;
                    errorParts.Add("sınav listesi");
                }

                SetListsLoading(false);

                if (errorParts.Count > 0)
                {
                    string failedTargets = string.Join(", ", errorParts);
                    await DisplayAlert(
                        "Bağlantı Uyarısı",
                        $"API sunucusundan {failedTargets} alınamadı. Yerel kuyruk çalışmaya devam ediyor; sunucu açıldığında 'Listeleri ve Kuyruğu Yenile' butonunu kullanabilirsiniz.",
                        "Tamam");
                }
            }
            catch (Exception ex)
            {
                SetListsLoading(false);
                LblInstitutionStudentsStatus.Text = "Sunucu bağlantısı kurulamadı.";
                LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#8C4A0E");
                await DisplayAlert(
                    "Bağlantı Uyarısı",
                    $"Sunucu verileri yüklenirken bir sorun oluştu ({ex.Message}). Yerel kuyruk çalışmaya devam ediyor.",
                    "Tamam");
            }
            finally
            {
                SetListsLoading(false);
                _isLoadingLists = false;
            }
        }

        private void SetListsLoading(bool isLoading)
        {
            BrdListsLoading.IsVisible = isLoading;
            AiListsLoading.IsRunning = isLoading;
            BtnRefreshLists.IsEnabled = !isLoading;
            PckInstitution.IsEnabled = !isLoading;
            PckExam.IsEnabled = !isLoading;
        }

        private async void PckInstitution_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_suppressInstitutionSelectionChanged)
                return;

            if (PckInstitution.SelectedItem is Institution selectedInstitution && selectedInstitution.Id > 0)
            {
                await LoadStudentsForInstitutionAsync(selectedInstitution, showAlertOnError: true);
            }
            else
            {
                CancelPendingStudentLoad();
                _studentIdByStudentNo.Clear();
                LblInstitutionStudentsStatus.Text = "Kurum seçildiğinde öğrenci listesi yüklenecektir.";
                LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#526071");
            }
        }

        private void CancelPendingStudentLoad()
        {
            _studentLoadVersion++;
            _studentLoadCts?.Cancel();
            _studentLoadCts = null;
        }

        private async Task LoadStudentsForInstitutionAsync(
            Institution selectedInstitution,
            bool showAlertOnError,
            List<string>? errorCollector = null)
        {
            CancelPendingStudentLoad();
            int loadVersion = _studentLoadVersion;
            using CancellationTokenSource cts = new();
            _studentLoadCts = cts;
            CancellationToken cancellationToken = cts.Token;

            LblInstitutionStudentsStatus.Text = $"'{selectedInstitution.Name}' kurumu için öğrenciler yükleniyor...";
            LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#526071");

            try
            {
                List<StudentItem> students = await _apiService.GetStudentsByInstitutionAsync(
                    selectedInstitution.Id,
                    cancellationToken) ?? new List<StudentItem>();

                if (loadVersion != _studentLoadVersion)
                    return;

                _studentIdByStudentNo.Clear();
                foreach (StudentItem student in students)
                {
                    string studentNo = student.StudentNo?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(studentNo) && student.Id > 0)
                    {
                        _studentIdByStudentNo[studentNo] = student.Id;
                    }
                }

                if (_studentIdByStudentNo.Count > 0)
                {
                    LblInstitutionStudentsStatus.Text =
                        $"Seçili kurumda {_studentIdByStudentNo.Count} öğrenci eşleştirmeye hazır.";
                    LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#1B5E3F");
                }
                else
                {
                    LblInstitutionStudentsStatus.Text = "Seçili kurumda kayıtlı öğrenci bulunamadı.";
                    LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#8C4A0E");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Kullanıcı farklı bir kuruma geçtiği için önceki yükleme iptal edildi.
            }
            catch (Exception)
            {
                if (loadVersion != _studentLoadVersion)
                    return;

                _studentIdByStudentNo.Clear();
                LblInstitutionStudentsStatus.Text =
                    "Öğrenci listesi sunucudan alınamadı. Bağlantıyı kontrol edip yenileyin.";
                LblInstitutionStudentsStatus.TextColor = Color.FromArgb("#8C4A0E");

                errorCollector?.Add("öğrenci listesi");

                if (showAlertOnError)
                {
                    await DisplayAlert(
                        "Bağlantı Uyarısı",
                        $"'{selectedInstitution.Name}' kurumuna ait öğrenci listesi alınamadı. Lütfen API sunucusunun çalıştığından emin olun.",
                        "Tamam");
                }
            }
            finally
            {
                if (ReferenceEquals(_studentLoadCts, cts))
                {
                    _studentLoadCts = null;
                }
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
            if (_isProcessing)
                return;

            _isProcessing = true;
            try
            {
                await Shell.Current.GoToAsync(nameof(PendingScansPage));
            }
            catch (Exception ex)
            {
                await DisplayAlert("Yönlendirme Hatası", ex.Message, "Tamam");
            }
            finally
            {
                _isProcessing = false;
            }
        }

        private async void BtnSyncReadyScans_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            _isProcessing = true;
            BtnSyncReadyScans.IsEnabled = false;
            PckInstitution.IsEnabled = false;

            try
            {
                if (PckInstitution.SelectedItem is not Institution selectedInstitution || selectedInstitution.Id <= 0)
                {
                    await DisplayAlert(
                        "Kurum Seçilmedi",
                        "Hazır optik formları göndermeden önce lütfen öğrenci eşleştirmesi için bir kurum seçin.",
                        "Tamam");
                    return;
                }

                if (_studentLoadCts is not null || CurrentStudentMap.Count == 0)
                {
                    await LoadStudentsForInstitutionAsync(selectedInstitution, showAlertOnError: false);
                }

                OmrBatchSyncResult syncResult = await _syncService.SyncReadyScansAsync(CurrentStudentMap);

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

                await DisplayAlert("Toplu Gönderim Sonucu", syncResult.SummaryMessage, "Tamam");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Gönderim Hatası", $"Toplu gönderim sırasında beklenmeyen bir hata oluştu: {ex.Message}", "Tamam");
            }
            finally
            {
                PckInstitution.IsEnabled = true;
                BtnSyncReadyScans.IsEnabled = true;
                _isProcessing = false;
            }
        }

        private async void BtnSaveOmrToApi_Clicked(object? sender, EventArgs e)
        {
            if (_lastScan is null)
            {
                await DisplayAlert("Uyarı", "Güncellenecek okutulmuş bir optik form bulunmuyor.", "Tamam");
                return;
            }

            string studentNo = OmrScanValidator.NormalizeStudentNo(EntStudentNo.Text);
            string booklet = OmrScanValidator.NormalizeBooklet(PckBooklet.SelectedItem as string);
            string answers = OmrScanValidator.NormalizeAnswers(EdtMarkedAnswers.Text);

            if (OmrScanValidator.TryFindInvalidAnswerChar(answers, out char invalidChar))
            {
                await DisplayAlert(
                    "Geçersiz Karakter",
                    $"Cevap dizisinde geçersiz '{invalidChar}' karakteri bulundu. Yalnızca A, B, C, D, E, '_' (boş) ve '?' (şüpheli) karakterleri kullanılabilir.",
                    "Tamam");
                return;
            }

            _lastScan.StudentNo = studentNo;
            _lastScan.BookletType = booklet;
            _lastScan.Answers = answers;
            _lastScan.Warnings = OmrScanValidator.BuildValidationWarnings(_lastScan);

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