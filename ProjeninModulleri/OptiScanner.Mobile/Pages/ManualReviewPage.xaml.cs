using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile.Pages
{
    public partial class ManualReviewPage : ContentPage, IQueryAttributable
    {
        private const double BaseImageWidth = 340.0;
        private const double BaseImageHeight = 453.0;
        private const double MinZoom = 1.0;
        private const double MaxZoom = 3.0;
        private const double ZoomStep = 0.5;

        private readonly PendingScanStore _scanStore;
        private Guid _targetScanId;
        private PendingOpticalScan? _currentScan;
        private double _zoomFactor = MinZoom;
        private bool _isPopulatingForm;
        private bool _isBusy;

        public ManualReviewPage(PendingScanStore scanStore)
        {
            InitializeComponent();
            _scanStore = scanStore;
            ApplyImageZoom(MinZoom);
        }

        public void ApplyQueryAttributes(IDictionary<string, object> query)
        {
            if (query.TryGetValue("id", out object? rawId) &&
                Guid.TryParse(rawId?.ToString(), out Guid parsedId))
            {
                _targetScanId = parsedId;
            }
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();

            if (_currentScan is null && _targetScanId != Guid.Empty)
            {
                await LoadScanAsync(_targetScanId);
            }
        }

        private async Task LoadScanAsync(Guid scanId)
        {
            if (_isBusy)
                return;

            _isBusy = true;
            try
            {
                PendingOpticalScan? record = await _scanStore.GetByIdAsync(scanId);
                if (record is null)
                {
                    await DisplayAlert("Kayıt Bulunamadı", "İncelenmek istenen optik form kaydı bulunamadı.", "Tamam");
                    await Shell.Current.GoToAsync("..");
                    return;
                }

                _currentScan = record;
                PopulateForm(record);
                await LoadAnnotatedImageNonLockingAsync(record.AnnotatedImagePath);
            }
            catch (Exception ex)
            {
                await DisplayAlert("Yükleme Hatası", $"Kayıt yüklenemedi: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void PopulateForm(PendingOpticalScan scan)
        {
            _isPopulatingForm = true;
            try
            {
                LblHeaderMeta.Text = $"{scan.ExamBadgeText} • {scan.FormattedScanDate}";
                EntStudentNo.Text = scan.StudentNo;
                PckBooklet.SelectedItem = scan.BookletType is "A" or "B" ? scan.BookletType : null;
                EdtMarkedAnswers.Text = scan.Answers;
            }
            finally
            {
                _isPopulatingForm = false;
            }

            RefreshLiveValidationState(preferOriginalWarnings: true);
        }

        // Dosyayı belleğe okuyarak yükler; böylece silme işlemi sırasında işletim sistemi dosya kilidi (IOException) oluşmaz.
        private async Task LoadAnnotatedImageNonLockingAsync(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            {
                SetImageAvailability(hasImage: false);
                return;
            }

            byte[] imageBytes = await File.ReadAllBytesAsync(imagePath);
            if (imageBytes.Length == 0)
            {
                SetImageAvailability(hasImage: false);
                return;
            }

            ImgAnnotatedForm.Source = ImageSource.FromStream(() => new MemoryStream(imageBytes));
            ApplyImageZoom(MinZoom);
            SetImageAvailability(hasImage: true);
        }

        private void SetImageAvailability(bool hasImage)
        {
            SvImageContainer.IsVisible = hasImage;
            LblNoImage.IsVisible = !hasImage;
            BtnZoomIn.IsEnabled = hasImage;
            BtnZoomOut.IsEnabled = hasImage;
            BtnZoomReset.IsEnabled = hasImage;
        }

        private void ApplyImageZoom(double targetZoom)
        {
            _zoomFactor = Math.Clamp(targetZoom, MinZoom, MaxZoom);
            ImgAnnotatedForm.WidthRequest = BaseImageWidth * _zoomFactor;
            ImgAnnotatedForm.HeightRequest = BaseImageHeight * _zoomFactor;
            BtnZoomReset.Text = $"{(int)Math.Round(_zoomFactor * 100)}%";
        }

        private void BtnZoomIn_Clicked(object? sender, EventArgs e)
        {
            ApplyImageZoom(_zoomFactor + ZoomStep);
        }

        private void BtnZoomOut_Clicked(object? sender, EventArgs e)
        {
            ApplyImageZoom(_zoomFactor - ZoomStep);
        }

        private void BtnZoomReset_Clicked(object? sender, EventArgs e)
        {
            ApplyImageZoom(MinZoom);
        }

        private void OnFormInputChanged(object? sender, TextChangedEventArgs e)
        {
            if (_isPopulatingForm)
                return;

            RefreshLiveValidationState(preferOriginalWarnings: false);
        }

        private void OnBookletChanged(object? sender, EventArgs e)
        {
            if (_isPopulatingForm)
                return;

            RefreshLiveValidationState(preferOriginalWarnings: false);
        }

        private void RefreshLiveValidationState(bool preferOriginalWarnings)
        {
            var draft = BuildDraftFromInputs();
            int totalQuestions = draft.Answers?.Length ?? 0;
            int unresolvedCount = draft.UnresolvedQuestionCount;

            LblQuestionCounter.Text = $"{totalQuestions} soru • {unresolvedCount} şüpheli";
            LblQuestionCounter.TextColor = unresolvedCount == 0
                ? Color.FromArgb("#A5D6A7")
                : Color.FromArgb("#FFAB91");

            bool hasInvalidChar = OmrScanValidator.TryFindInvalidAnswerChar(draft.Answers ?? string.Empty, out char badChar);
            bool isReady = draft.CanBeApproved && !hasInvalidChar;

            if (isReady)
            {
                BrdLiveStatus.BackgroundColor = Color.FromArgb("#1B2E1E");
                BrdLiveStatus.Stroke = Color.FromArgb("#4CAF50");
                LblLiveStatus.Text = "Gönderime Hazır";
                LblLiveStatus.TextColor = Color.FromArgb("#A5D6A7");

                BrdWarnings.IsVisible = false;
                LblWarnings.Text = string.Empty;
            }
            else
            {
                BrdLiveStatus.BackgroundColor = Color.FromArgb("#2A1D19");
                BrdLiveStatus.Stroke = Color.FromArgb("#FF7043");
                LblLiveStatus.Text = "Eksik / Şüpheli Alan Var";
                LblLiveStatus.TextColor = Color.FromArgb("#FFAB91");

                List<string> warnings = preferOriginalWarnings && _currentScan is { Warnings.Count: > 0 }
                    ? new List<string>(_currentScan.Warnings)
                    : OmrScanValidator.BuildValidationWarnings(draft);

                if (hasInvalidChar)
                {
                    warnings.Insert(0, $"Cevap dizisinde geçersiz karakter var: '{badChar}'");
                }

                LblWarnings.Text = string.Join(Environment.NewLine, warnings);
                BrdWarnings.IsVisible = warnings.Count > 0;
            }
        }

        private PendingOpticalScan BuildDraftFromInputs()
        {
            return new PendingOpticalScan
            {
                StudentNo = OmrScanValidator.NormalizeStudentNo(EntStudentNo.Text),
                BookletType = OmrScanValidator.NormalizeBooklet(PckBooklet.SelectedItem as string),
                Answers = OmrScanValidator.NormalizeAnswers(EdtMarkedAnswers.Text)
            };
        }

        private async void BtnApproveAndSave_Clicked(object? sender, EventArgs e)
        {
            await SaveChangesAsync();
        }

        private async void BtnDeleteRecord_Clicked(object? sender, EventArgs e)
        {
            await DeleteCurrentScanAsync();
        }

        private async Task SaveChangesAsync()
        {
            if (_isBusy || _currentScan is null)
                return;

            string studentNo = OmrScanValidator.NormalizeStudentNo(EntStudentNo.Text);
            string booklet = OmrScanValidator.NormalizeBooklet(PckBooklet.SelectedItem as string);
            string answers = OmrScanValidator.NormalizeAnswers(EdtMarkedAnswers.Text);

            if (OmrScanValidator.TryFindInvalidAnswerChar(answers, out char invalidChar))
            {
                await DisplayAlert(
                    "Geçersiz Karakter",
                    $"Cevap dizisinde geçersiz '{invalidChar}' karakteri bulundu. Yalnızca A, B, C, D, E, '_' ve '?' kullanabilirsiniz.",
                    "Tamam");
                return;
            }

            _currentScan.StudentNo = studentNo;
            _currentScan.BookletType = booklet;
            _currentScan.Answers = answers;
            _currentScan.Warnings = OmrScanValidator.BuildValidationWarnings(_currentScan);

            if (!_currentScan.CanBeApproved)
            {
                string remainingIssues = string.Join("\n• ", _currentScan.Warnings);
                bool saveAsPending = await DisplayAlert(
                    "Eksik Alanlar Mevcut",
                    $"Form henüz gönderime hazır değil:\n• {remainingIssues}\n\nYaptığınız kısmi değişiklikler yine de 'Askıda' olarak kaydedilsin mi?",
                    "Kısmi Kaydet",
                    "Düzenlemeye Dön");

                if (!saveAsPending)
                    return;
            }
            else
            {
                bool confirmApproval = await DisplayAlert(
                    "Doğrulamayı Onayla",
                    $"Öğrenci No: {studentNo} | Kitapçık: {booklet}\nToplam Cevap: {answers.Length}\n\nBu optik form 'Gönderime Hazır' olarak kaydedilecek. Onaylıyor musunuz?",
                    "Onayla ve Kaydet",
                    "Vazgeç");

                if (!confirmApproval)
                    return;
            }

            _isBusy = true;
            try
            {
                await _scanStore.UpdateAsync(_currentScan);
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Kaydetme Hatası", $"Değişiklikler kaydedilemedi: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }

        private async Task DeleteCurrentScanAsync()
        {
            if (_isBusy || _currentScan is null)
                return;

            bool confirmed = await DisplayAlert(
                "Kaydı Sil",
                "Bu optik form kaydı ve görseli kalıcı olarak silinecek. Onaylıyor musunuz?",
                "Sil",
                "Vazgeç");

            if (!confirmed)
                return;

            _isBusy = true;
            try
            {
                ImgAnnotatedForm.Source = null;
                await _scanStore.DeleteAsync(_currentScan.Id);
                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Silme Hatası", $"Kayıt silinemedi: {ex.Message}", "Tamam");
            }
            finally
            {
                _isBusy = false;
            }
        }
    }
}
