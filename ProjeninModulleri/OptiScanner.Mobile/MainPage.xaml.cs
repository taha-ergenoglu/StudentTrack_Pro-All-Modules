using OptiScanner.Mobile.Models;
using OptiScanner.Mobile.Services;

namespace OptiScanner.Mobile
{
    public partial class MainPage : ContentPage
    {
        private readonly PendingScanStore _scanStore;
        private bool _isProcessing;
        private readonly OmrImageProcessor _omrProcessor = new();


        public MainPage(PendingScanStore scanStore)
        {
            InitializeComponent();
            _scanStore = scanStore;
        }
        private async Task RefreshQueueCountsAsync()
        {
            List<PendingOpticalScan> pendingList = await _scanStore.GetPendingAsync();
            List<PendingOpticalScan> readyList = await _scanStore.GetReadyToSyncAsync();
            int pendingCount = pendingList.Count;
            int readyCount = readyList.Count;
            LblPendingCount.Text = $"Askıda: {pendingCount}";
            LblReadyCount.Text = $"Gönderilmeye hazır: {readyCount}";
        }

        //OnAppearing methodu bizim kendi oluşturduğumuz method değildir. MainPage sınıfının miras olarak aldığı ContentPage ve onun bir üst sınıfı olan Page sınıfında virtual olarak tanımlı olan bir yaşam deöngüsü methodudur. Bunu kendi projemize uyarlamamız için mutlaka ezememiz (override etmemiz) gerekir
        //Bir sayfa ekranda göründüğünde bu method tetiklenir
        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await RefreshQueueCountsAsync(); // uygulama yeniden açıldığında veya bir sayfadan tekrardan ana sayfaya dönüldüğünde sayılar tekrardan güncellenir
        }

        //Ortak kaydetme ve durum güncelleme methodu
        private async Task SaveAndShowResultAsync(OmrScanResult scanResult, int examId)
        {
            if (examId != 0 && scanResult != null)
            {
                PendingOpticalScan savedRecord = await _scanStore.SaveFromScanResultAsync(scanResult, examId);
                if(savedRecord.SituationStatus==ScanStatus.Pending)
                {
                    LblWarningText.Text = "Optik okunamadı askıda bekletiliyor";
                }
                else if(savedRecord.SituationStatus==ScanStatus.Solved)
                {
                    LblWarningText.Text = "Optik okunama başarılı";
                }
                await RefreshQueueCountsAsync();
            }
            else
            {
                await DisplayAlert("Uyarı", "Geçersiz okuma işlemi", "Cancel");
            }
        }

        private async void BtnRefreshLists_Clicked(object? sender, EventArgs e)
        {
            // Askıdaki ve gönderime hazır listeleri yenileme işlemi 
            await RefreshQueueCountsAsync();
        }

        // 1. KAMERA İLE ÇEK BUTONU
        private async void BtnCapturePhoto_Clicked(object? sender, EventArgs e)
        {
            if (_isProcessing)
                return;

            int? examId = await GetSelectedExamIdOrWarnAsync();
            if (examId is null)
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

                await ProcessPhotoAsync(photo, examId.Value);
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

            int? examId = await GetSelectedExamIdOrWarnAsync();
            if (examId is null)
                return;

            try
            {
                FileResult? photo = await MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions
                {
                    Title = "Optik Form Görüntüsü Seçin"
                });

                if (photo is null)
                    return;

                await ProcessPhotoAsync(photo, examId.Value);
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

            // API bağlantısı olmadan da yerel kuyruğu test edebilmek için sınav seçilmediyse varsayılan 1 atanır.
            int examId = TryGetSelectedExamId() ?? 1;

            _isProcessing = true;
            LblImageStatus.Text = "Test optik formu üretiliyor ve işleniyor...";

            try
            {
                // NOT: OmrImageProcessor içinde hazır bir simülasyon metodunuz varsa bu bloğu onunla değiştirin.
                // Örnek: OmrScanResult scanResult = await Task.Run(() => _omrProcessor.GenerateAndProcessSampleSheet());
                OmrScanResult scanResult = new()
                {
                    ReadStudentNo = "10001",                 // Askıda (Pending) testi için "100" veya "" yapabilirsiniz
                    ReadBooklet = "A",
                    ReadAnswers = "ABCD_ACDE",            // '?' içerdiği için kayıt Pending durumuna düşer; temizlerseniz Solved olur
                    SuspiciousCount = 0,
                    Warnings = new List<string> { },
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
        private async Task ProcessPhotoAsync(FileResult photo, int examId)
        {
            _isProcessing = true;
            LblImageStatus.Text = "Optik form işleniyor, lütfen bekleyin...";

            try
            {
                await using Stream stream = await photo.OpenReadAsync();
                using MemoryStream memoryStream = new();
                await stream.CopyToAsync(memoryStream);
                byte[] imageBytes = memoryStream.ToArray();

                // OpenCV işlemi arayüzü dondurmaması için arka plan iş parçacığında çalıştırılır.
                // NOT: ProcessOmrSheet metodunuz byte[] yerine dosya yolu (string) alıyorsa photo.FullPath gönderin.
                OmrScanResult scanResult = await Task.Run(() =>
                {
                    using MemoryStream processStream = new(imageBytes);
                    return _omrProcessor.ProcessOmrSheet(processStream);
                });

                byte[] previewBytes = scanResult.AnnotatedImageBytes is { Length: > 0 }
                    ? scanResult.AnnotatedImageBytes
                    : imageBytes;

                UpdatePreviewImage(previewBytes);
                LblImageStatus.Text = $"İşlendi: {photo.FileName}";

                await SaveAndShowResultAsync(scanResult, examId);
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

        // ÖNİZLEME GÖRSELİNİ GÜNCELLEME
        private void UpdatePreviewImage(byte[]? imageBytes)
        {
            if (imageBytes is { Length: > 0 })
            {
                ImgPreview.Source = ImageSource.FromStream(() => new MemoryStream(imageBytes));
            }
            else
            {
                ImgPreview.Source = null;
            }
        }

        // SEÇİLİ SINAV ID'SİNİ ALMA YARDIMCILARI
        private int? TryGetSelectedExamId()
        {
            // NOT: "ExamItem" yerine PckExam.ItemsSource içine verdiğiniz gerçek sınav model sınıfınızın adını yazın (ör. ExamDto veya Exam).
            if (PckExam.SelectedItem is ExamItem selectedExam && selectedExam.Id > 0)
            {
                return selectedExam.Id;
            }

            return null;
        }

        private async Task<int?> GetSelectedExamIdOrWarnAsync()
        {
            int? examId = TryGetSelectedExamId();
            if (examId is null)
            {
                await DisplayAlert("Sınav Seçilmedi", "Tarama yapmadan önce lütfen listeden bir sınav seçin.", "Tamam");
            }

            return examId;
        }

        private async void BtnOpenPendingScans_Clicked(object? sender, EventArgs e)
        {
            // Askıda kalanlar sayfası oluşturulduğunda yönlendirme buraya eklenecek
            await DisplayAlert("Bilgi", "Askıdakiler ekranı bir sonraki adımda bağlanacak.", "Tamam");
        }

        private async void BtnSyncReadyScans_Clicked(object? sender, EventArgs e)
        {
            // Gönderime hazır (Solved) kayıtları API'ye aktarma işlemi buraya eklenecek
            await DisplayAlert("Bilgi", "Toplu gönderim işlemi bir sonraki adımda bağlanacak.", "Tamam");
        }

        private async void BtnSaveOmrToApi_Clicked(object? sender, EventArgs e)
        {
            // Son okunan formdaki manuel düzenlemeleri güncelleme işlemi buraya eklenecek
            await DisplayAlert("Bilgi", "Hızlı güncelleme işlemi buraya eklenecek.", "Tamam");
        }
    }
}