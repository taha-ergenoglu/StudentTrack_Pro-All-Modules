using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OptiCenter.Models;

namespace OptiCenter
{
    // Kurum API Modeli
    public class InstitutionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    // Yeni kurum kaydı / şifre sıfırlama sonrası API'nin döndüğü kurum ID + geçici şifre paketi
    public class InstitutionCredentialDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string TemporaryPassword { get; set; } = string.Empty;
    }

    public class QuestionRowItem : INotifyPropertyChanged
    {
        private int _questionNoB;
        private string _trueAnswer = "A";
        private string _achievementString = string.Empty;

        [JsonIgnore]
        public string SectionName { get; set; } = string.Empty;

        public int QuestionNoA { get; set; }

        public int QuestionNoB
        {
            get => _questionNoB;
            set { if (_questionNoB != value) { _questionNoB = value; OnPropertyChanged(nameof(QuestionNoB)); } }
        }

        public string TrueAnswer
        {
            get => _trueAnswer;
            set { if (_trueAnswer != value) { _trueAnswer = value; OnPropertyChanged(nameof(TrueAnswer)); } }
        }

        public string AchievementString
        {
            get => _achievementString;
            set { if (_achievementString != value) { _achievementString = value; OnPropertyChanged(nameof(AchievementString)); } }
        }

        public double Difficulty { get; set; } = 0.0;
        public double Discrimination { get; set; } = 1.0;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public partial class MainWindow : Window
    {
        public ObservableCollection<QuestionRowItem> QuestionList { get; set; } = new ObservableCollection<QuestionRowItem>();
        public ObservableCollection<InstitutionDto> InstitutionList { get; set; } = new ObservableCollection<InstitutionDto>();
        public ObservableCollection<ExamSummaryItemDto> EvalExamList { get; set; } = new ObservableCollection<ExamSummaryItemDto>();
        public ObservableCollection<StudentExamEvaluationDto> EvaluatedStudentList { get; set; } = new ObservableCollection<StudentExamEvaluationDto>();
        public ObservableCollection<QuestionCalibrationItemDto> CalibratedQuestionList { get; set; } = new ObservableCollection<QuestionCalibrationItemDto>();

        private bool _suppressEvalExamSelectionChanged;

        // Kendi API port numaranızı buraya yazınız
        private readonly HttpClient _httpClient = new HttpClient
        {
            BaseAddress = new Uri("https://localhost:7242/")
        };

        public MainWindow()
        {
            InitializeComponent();
            DpExamDate.SelectedDate = DateTime.Now;

            ColTrueAnswer.ItemsSource = new string[] { "A", "B", "C", "D", "E" };
            DgAchievements.ItemsSource = QuestionList;

            DgInstitutions.ItemsSource = InstitutionList;

            CmbEvalExams.ItemsSource = EvalExamList;
            DgEvaluatedStudents.ItemsSource = EvaluatedStudentList;
            DgCalibratedQuestions.ItemsSource = CalibratedQuestionList;
        }

        // =========================================================================
        // SOL MENÜ NAVİGASYON GEÇİŞLERİ
        // =========================================================================
        private void ShowActiveView(Grid targetView)
        {
            ViewExamCreation.Visibility = targetView == ViewExamCreation ? Visibility.Visible : Visibility.Collapsed;
            ViewInstitutionStudent.Visibility = targetView == ViewInstitutionStudent ? Visibility.Visible : Visibility.Collapsed;
            ViewOpticalResults.Visibility = targetView == ViewOpticalResults ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnNavExam_Click(object sender, RoutedEventArgs e)
        {
            ShowActiveView(ViewExamCreation);
        }

        private async void BtnNavInstitution_Click(object sender, RoutedEventArgs e)
        {
            ShowActiveView(ViewInstitutionStudent);
            await LoadInstitutionsAsync();
        }

        private async void BtnNavOpticalResults_Click(object sender, RoutedEventArgs e)
        {
            ShowActiveView(ViewOpticalResults);
            await LoadEvalExamsAsync();
        }

        // =========================================================================
        // EKRAN 2.5: OKUNAN OPTİK VERİLER & 2PL IRT ZORLUK KALİBRASYONU
        // =========================================================================
        private void SetOpticalEvalControlsEnabled(bool isEnabled)
        {
            CmbEvalExams.IsEnabled = isEnabled;
            BtnRefreshEvalExams.IsEnabled = isEnabled;
            BtnRunIrtCalibration.IsEnabled = isEnabled;
        }

        private void SetEvalSummaryInfo(string message, Brush foreground)
        {
            TxtEvalSummaryInfo.Text = message;
            TxtEvalSummaryInfo.Foreground = foreground;
        }

        private async void BtnRefreshEvalExams_Click(object sender, RoutedEventArgs e)
        {
            await LoadEvalExamsAsync();
        }

        private async Task LoadEvalExamsAsync()
        {
            ExamSummaryItemDto? examToEvaluate = null;

            try
            {
                SetOpticalEvalControlsEnabled(false);
                SetEvalSummaryInfo("Kayıtlı sınav listesi yükleniyor...", Brushes.DimGray);

                var exams = await _httpClient.GetFromJsonAsync<List<ExamSummaryItemDto>>("api/Exam");

                _suppressEvalExamSelectionChanged = true;
                try
                {
                    int? previousSelectedId = (CmbEvalExams.SelectedItem as ExamSummaryItemDto)?.Id;
                    EvalExamList.Clear();

                    if (exams != null)
                    {
                        foreach (var exam in exams)
                            EvalExamList.Add(exam);
                    }

                    if (previousSelectedId.HasValue && EvalExamList.Any(x => x.Id == previousSelectedId.Value))
                    {
                        CmbEvalExams.SelectedValue = previousSelectedId.Value;
                    }
                    else if (EvalExamList.Count > 0)
                    {
                        CmbEvalExams.SelectedIndex = 0;
                    }

                    examToEvaluate = CmbEvalExams.SelectedItem as ExamSummaryItemDto;
                }
                finally
                {
                    _suppressEvalExamSelectionChanged = false;
                }

                if (examToEvaluate == null)
                {
                    EvaluatedStudentList.Clear();
                    CalibratedQuestionList.Clear();
                    SetEvalSummaryInfo(
                        "Sistemde henüz kayıtlı sınav bulunamadı. Önce 'Sınav & Şablon Oluştur' ekranından bir sınav tanımlayabilirsiniz.",
                        new SolidColorBrush(Color.FromRgb(180, 83, 9)));
                }
            }
            catch (Exception ex)
            {
                EvaluatedStudentList.Clear();
                CalibratedQuestionList.Clear();
                SetEvalSummaryInfo($"Sınav listesi alınamadı: {ex.Message}", Brushes.Crimson);
                MessageBox.Show(
                    $"Sınav listesi yüklenirken bağlantı hatası oluştu:\n{ex.Message}",
                    "API Bağlantı Hatası",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetOpticalEvalControlsEnabled(true);
            }

            if (examToEvaluate != null)
            {
                await EvaluateExamAsync(examToEvaluate.Id);
            }
        }

        private async void CmbEvalExams_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressEvalExamSelectionChanged)
                return;

            if (CmbEvalExams.SelectedItem is ExamSummaryItemDto selectedExam)
            {
                await EvaluateExamAsync(selectedExam.Id);
            }
        }

        private async Task EvaluateExamAsync(int examId)
        {
            try
            {
                SetOpticalEvalControlsEnabled(false);
                SetEvalSummaryInfo("Seçili sınavın optik okuma sonuçları ve IRT parametreleri hesaplanıyor...", Brushes.DimGray);

                HttpResponseMessage response = await _httpClient.GetAsync($"api/Analysis/exam/{examId}/evaluate");

                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    EvaluatedStudentList.Clear();
                    CalibratedQuestionList.Clear();
                    SetEvalSummaryInfo($"Değerlendirme verisi alınamadı ({(int)response.StatusCode}): {errorBody}", Brushes.Crimson);
                    MessageBox.Show(
                        $"Sınav değerlendirme verileri alınırken hata oluştu ({response.StatusCode}):\n{errorBody}",
                        "Değerlendirme Hatası",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                ExamEvaluationResponseDto? evaluation =
                    await response.Content.ReadFromJsonAsync<ExamEvaluationResponseDto>();

                if (evaluation == null)
                {
                    EvaluatedStudentList.Clear();
                    CalibratedQuestionList.Clear();
                    SetEvalSummaryInfo("Sunucudan boş değerlendirme yanıtı döndü.", Brushes.Crimson);
                    return;
                }

                ApplyEvaluationResponseToUi(evaluation);
            }
            catch (Exception ex)
            {
                EvaluatedStudentList.Clear();
                CalibratedQuestionList.Clear();
                SetEvalSummaryInfo($"Değerlendirme sırasında bağlantı hatası: {ex.Message}", Brushes.Crimson);
                MessageBox.Show(
                    $"Sınav sonuçları yüklenirken hata oluştu:\n{ex.Message}",
                    "Bağlantı Hatası",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetOpticalEvalControlsEnabled(true);
            }
        }

        private async void BtnRunIrtCalibration_Click(object sender, RoutedEventArgs e)
        {
            if (CmbEvalExams.SelectedItem is not ExamSummaryItemDto selectedExam)
            {
                MessageBox.Show(
                    "Lütfen önce IRT zorluk kalibrasyonu çalıştırılacak bir sınav seçiniz.",
                    "Sınav Seçilmedi",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                SetOpticalEvalControlsEnabled(false);
                SetEvalSummaryInfo(
                    $"'{selectedExam.Name}' sınavı için 2PL IRT zorluk (b), ayırt edicilik (a) ve yetenek (θ) kalibrasyonu çalıştırılıyor...",
                    Brushes.DimGray);

                HttpResponseMessage response = await _httpClient.PostAsync(
                    $"api/Analysis/exam/{selectedExam.Id}/calibrate-irt",
                    content: null);

                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    SetEvalSummaryInfo($"IRT kalibrasyonu başarısız ({(int)response.StatusCode}): {errorBody}", Brushes.Crimson);
                    MessageBox.Show(
                        $"2PL IRT kalibrasyonu çalıştırılırken API hatası oluştu ({response.StatusCode}):\n{errorBody}",
                        "IRT Kalibrasyon Hatası",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }

                ExamEvaluationResponseDto? evaluation =
                    await response.Content.ReadFromJsonAsync<ExamEvaluationResponseDto>();

                if (evaluation == null)
                {
                    SetEvalSummaryInfo("Kalibrasyon tamamlandı ancak sunucudan boş yanıt döndü.", Brushes.Crimson);
                    return;
                }

                ApplyEvaluationResponseToUi(evaluation);

                string statusLine = string.IsNullOrWhiteSpace(evaluation.StatusMessage)
                    ? (evaluation.IsCalibrated ? "2PL IRT parametreleri başarıyla hesaplandı ve kaydedildi." : "Kalibrasyon tamamlanamadı.")
                    : evaluation.StatusMessage;

                string questionStats = string.Empty;
                if (evaluation.Questions is { Count: > 0 })
                {
                    var hardest = evaluation.Questions.OrderByDescending(q => q.Difficulty).First();
                    var easiest = evaluation.Questions.OrderBy(q => q.Difficulty).First();
                    questionStats =
                        $"\nEn Zor Soru: A-{hardest.QuestionNoA} (b = {hardest.Difficulty:F3}, a = {hardest.Discrimination:F3})" +
                        $"\nEn Kolay Soru: A-{easiest.QuestionNoA} (b = {easiest.Difficulty:F3}, a = {easiest.Discrimination:F3})";
                }

                MessageBox.Show(
                    $"Sınav: {evaluation.ExamName}\n" +
                    $"Katılımcı Sayısı: {evaluation.ParticipantCount} Öğrenci\n" +
                    $"Soru Sayısı: {evaluation.QuestionCount}\n" +
                    $"Ortalama Net: {evaluation.AverageNet:F2}" +
                    questionStats +
                    $"\n\nDurum: {statusLine}",
                    evaluation.IsCalibrated ? "2PL IRT Kalibrasyonu Tamamlandı" : "IRT Kalibrasyon Bilgilendirmesi",
                    MessageBoxButton.OK,
                    evaluation.IsCalibrated ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                SetEvalSummaryInfo($"IRT kalibrasyonu sırasında beklenmeyen hata: {ex.Message}", Brushes.Crimson);
                MessageBox.Show(
                    $"2PL IRT kalibrasyonu sırasında bağlantı hatası oluştu:\n{ex.Message}",
                    "Bağlantı Hatası",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetOpticalEvalControlsEnabled(true);
            }
        }

        private void ApplyEvaluationResponseToUi(ExamEvaluationResponseDto evaluation)
        {
            EvaluatedStudentList.Clear();
            if (evaluation.Students != null)
            {
                foreach (var student in evaluation.Students)
                    EvaluatedStudentList.Add(student);
            }

            CalibratedQuestionList.Clear();
            if (evaluation.Questions != null)
            {
                foreach (var question in evaluation.Questions)
                    CalibratedQuestionList.Add(question);
            }

            string calibrationState = evaluation.IsCalibrated
                ? "2PL IRT Kalibre Edildi"
                : "Ön Değerlendirme (Kalibrasyon Bekleniyor)";

            string statusDetail = string.IsNullOrWhiteSpace(evaluation.StatusMessage)
                ? string.Empty
                : $"  |  {evaluation.StatusMessage}";

            string summaryText =
                $"Katılımcı: {evaluation.ParticipantCount} Öğrenci  •  " +
                $"Soru Sayısı: {evaluation.QuestionCount}  •  " +
                $"Ortalama Net: {evaluation.AverageNet:F2}  •  " +
                $"Durum: {calibrationState}{statusDetail}";

            Brush summaryBrush = evaluation.ParticipantCount == 0
                ? new SolidColorBrush(Color.FromRgb(180, 83, 9))
                : (evaluation.IsCalibrated
                    ? new SolidColorBrush(Color.FromRgb(21, 128, 61))
                    : Brushes.MidnightBlue);

            SetEvalSummaryInfo(summaryText, summaryBrush);
        }

        // =========================================================================
        // EKRAN 2: KURUM YÖNETİMİ METOTLARI
        // =========================================================================
        private async void BtnRefreshInstitutions_Click(object sender, RoutedEventArgs e)
        {
            await LoadInstitutionsAsync();
        }

        private async Task LoadInstitutionsAsync()
        {
            try
            {
                TxtInstStatus.Text = "Kurumlar yükleniyor...";
                var institutions = await _httpClient.GetFromJsonAsync<List<InstitutionDto>>("api/Institution");

                InstitutionList.Clear();
                if (institutions != null)
                {
                    foreach (var inst in institutions)
                        InstitutionList.Add(inst);
                }

                TxtInstStatus.Text = $"{InstitutionList.Count} kurum listelendi.";
            }
            catch (Exception ex)
            {
                TxtInstStatus.Text = "Kurumlar yüklenemedi.";
                MessageBox.Show($"Kurum listesi alınırken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnAddInstitution_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtInstitutionName.Text))
            {
                MessageBox.Show("Lütfen kurum adını giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                BtnAddInstitution.IsEnabled = false;
                var payload = new { Name = TxtInstitutionName.Text.Trim() };
                var response = await _httpClient.PostAsJsonAsync("api/Institution", payload);

                if (response.IsSuccessStatusCode)
                {
                    var credentials = await response.Content.ReadFromJsonAsync<InstitutionCredentialDto>();

                    TxtInstitutionName.Text = string.Empty;
                    await LoadInstitutionsAsync();

                    if (credentials != null)
                    {
                        ShowInstitutionCredentials(credentials, "Kurum Başarıyla Eklendi");
                    }
                    else
                    {
                        MessageBox.Show("Kurum başarıyla eklendi.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    string err = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"Kurum eklenemedi ({response.StatusCode}):\n{err}", "API Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bağlantı hatası:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnAddInstitution.IsEnabled = true;
            }
        }

        // Seçili kurum için yeni 8 haneli geçici şifre üretir; eski şifre silinip yerine yenisinin hash'i yazılır.
        private async void BtnResetInstitutionPassword_Click(object sender, RoutedEventArgs e)
        {
            if (DgInstitutions.SelectedItem is not InstitutionDto selectedInstitution)
            {
                MessageBox.Show("Lütfen tablodan şifresi sıfırlanacak kurumu seçiniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirmation = MessageBox.Show(
                $"'{selectedInstitution.Name}' (ID: {selectedInstitution.Id}) kurumunun mevcut şifresi silinecek ve yeni bir geçici şifre üretilecek.\n\nDevam etmek istiyor musunuz?",
                "Şifre Sıfırlama Onayı",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirmation != MessageBoxResult.Yes)
                return;

            try
            {
                BtnResetInstitutionPassword.IsEnabled = false;
                var response = await _httpClient.PostAsync($"api/Institution/{selectedInstitution.Id}/reset-password", null);

                if (response.IsSuccessStatusCode)
                {
                    var credentials = await response.Content.ReadFromJsonAsync<InstitutionCredentialDto>();
                    if (credentials != null)
                    {
                        ShowInstitutionCredentials(credentials, "Şifre Sıfırlandı");
                    }
                }
                else
                {
                    string err = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"Şifre sıfırlanamadı ({response.StatusCode}):\n{err}", "API Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bağlantı hatası:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnResetInstitutionPassword.IsEnabled = true;
            }
        }

        private static void ShowInstitutionCredentials(InstitutionCredentialDto credentials, string title)
        {
            MessageBox.Show(
                $"Kurum: {credentials.Name}\n" +
                $"Kurum ID: {credentials.Id}\n" +
                $"Geçici Şifre: {credentials.TemporaryPassword}\n\n" +
                "Bu şifre yalnızca bir kez gösterilir. Kuruma iletilmeden önce not alınız (Ctrl+C ile kopyalayabilirsiniz).\n" +
                "Kurum ilk girişte bu geçici şifreyi değiştirmek zorundadır.",
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // =========================================================================
        // EKRAN 1: SINAV VE CEVAP ANAHTARI METOTLARI (Mevcut Yapı Korundu)
        // =========================================================================
        private void CmbExamType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbExamType.SelectedItem is ComboBoxItem selectedItem)
            {
                string examType = selectedItem.Content.ToString() ?? "";

                TxtQuestionCount.Text = examType switch
                {
                    "TYT" => "120",
                    "AYT" => "160",
                    "YDT" => "80",
                    "YÖKDİL" => "80",
                    "YDS" => "80",
                    "KPSS" => "120",
                    "LGS" => "90",
                    _ => "40"
                };

                TxtExamName.Text = $"{examType} Deneme Sınavı - {DateTime.Now:dd.MM.yyyy}";
                GenerateQuestionRows(examType);
            }
        }

        private void BtnGenerateGrid_Click(object sender, RoutedEventArgs e)
        {
            string examType = (CmbExamType.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "Özel Sınav";
            GenerateQuestionRows(examType);
        }

        private void GenerateQuestionRows(string examType)
        {
            if (!int.TryParse(TxtQuestionCount.Text, out int count) || count <= 0)
            {
                MessageBox.Show("Lütfen geçerli bir soru sayısı giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            QuestionList.Clear();

            for (int i = 1; i <= count; i++)
            {
                string section = GetDefaultSectionName(examType, i);

                QuestionList.Add(new QuestionRowItem
                {
                    SectionName = section,
                    QuestionNoA = i,
                    QuestionNoB = i,
                    TrueAnswer = "A",
                    AchievementString = $"{section} - Soru {i} Kazanımı"
                });
            }

            TxtStatus.Text = $"{examType} şablonu ({count} soru) yüklendi.";
        }

        private string GetDefaultSectionName(string examType, int qNo)
        {
            return examType switch
            {
                "TYT" => qNo <= 40 ? "Türkçe" : qNo <= 60 ? "Sosyal Bilimler" : qNo <= 100 ? "Temel Matematik" : "Fen Bilimleri",
                "LGS" => qNo <= 20 ? "Türkçe" : qNo <= 30 ? "T.C. İnkılap Tarihi" : qNo <= 40 ? "Din Kültürü" : qNo <= 50 ? "Yabancı Dil" : qNo <= 70 ? "Matematik" : "Fen Bilimleri",
                "KPSS" => qNo <= 30 ? "Genel Yetenek (Türkçe)" : qNo <= 60 ? "Genel Yetenek (Matematik)" : qNo <= 87 ? "Tarih" : qNo <= 105 ? "Coğrafya" : "Vatandaşlık & Güncel",
                "YDT" or "YÖKDİL" or "YDS" => "Yabancı Dil",
                "AYT" => qNo <= 40 ? "Türk Dili ve Edebiyatı-Sosyal-1" : qNo <= 80 ? "Sosyal Bilimler-2" : qNo <= 120 ? "Matematik" : "Fen Bilimleri",
                _ => "Genel"
            };
        }

        private void BtnPasteExcel_Click(object sender, RoutedEventArgs e)
        {
            if (QuestionList.Count == 0)
            {
                MessageBox.Show("Lütfen önce bir sınav şablonu yükleyin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!Clipboard.ContainsText())
            {
                MessageBox.Show("Panoda metin verisi bulunamadı. Lütfen Excel tablosundan verileri kopyalayın (Ctrl+C).", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string clipboardText = Clipboard.GetText();
            var lines = clipboardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            int updatedCount = 0;
            int listIndex = 0;

            for (int i = 0; i < lines.Length && listIndex < QuestionList.Count; i++)
            {
                var cols = lines[i].Split(new[] { '\t', ';' });

                if (i == 0 && cols.Any(c => c.Contains("Soru", StringComparison.OrdinalIgnoreCase) ||
                                            c.Contains("Kitapçık", StringComparison.OrdinalIgnoreCase) ||
                                            c.Contains("Kazanım", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                QuestionRowItem targetRow = QuestionList[listIndex];

                if (cols.Length >= 5)
                {
                    if (int.TryParse(cols[1].Trim(), out int qNoA))
                        targetRow = QuestionList.FirstOrDefault(q => q.QuestionNoA == qNoA) ?? QuestionList[listIndex];

                    if (!string.IsNullOrWhiteSpace(cols[0]))
                        targetRow.SectionName = cols[0].Trim();

                    if (int.TryParse(cols[2].Trim(), out int qNoB))
                        targetRow.QuestionNoB = qNoB;

                    string ans = cols[3].Trim().ToUpperInvariant();
                    if (new[] { "A", "B", "C", "D", "E" }.Contains(ans))
                        targetRow.TrueAnswer = ans;

                    targetRow.AchievementString = cols[4].Trim();
                    updatedCount++;
                    listIndex++;
                }
                else if (cols.Length == 4)
                {
                    if (int.TryParse(cols[0].Trim(), out int qNoA) && int.TryParse(cols[1].Trim(), out int qNoB))
                    {
                        targetRow = QuestionList.FirstOrDefault(q => q.QuestionNoA == qNoA) ?? QuestionList[listIndex];
                        targetRow.QuestionNoB = qNoB;

                        string ans = cols[2].Trim().ToUpperInvariant();
                        if (new[] { "A", "B", "C", "D", "E" }.Contains(ans))
                            targetRow.TrueAnswer = ans;

                        targetRow.AchievementString = cols[3].Trim();
                    }
                    else if (int.TryParse(cols[1].Trim(), out int qNoA2))
                    {
                        targetRow = QuestionList.FirstOrDefault(q => q.QuestionNoA == qNoA2) ?? QuestionList[listIndex];
                        targetRow.SectionName = cols[0].Trim();

                        string ans = cols[2].Trim().ToUpperInvariant();
                        if (new[] { "A", "B", "C", "D", "E" }.Contains(ans))
                            targetRow.TrueAnswer = ans;

                        targetRow.AchievementString = cols[3].Trim();
                    }
                    updatedCount++;
                    listIndex++;
                }
                else if (cols.Length == 3)
                {
                    if (int.TryParse(cols[0].Trim(), out int qNoB))
                        targetRow.QuestionNoB = qNoB;

                    string ans = cols[1].Trim().ToUpperInvariant();
                    if (new[] { "A", "B", "C", "D", "E" }.Contains(ans))
                        targetRow.TrueAnswer = ans;

                    targetRow.AchievementString = cols[2].Trim();
                    updatedCount++;
                    listIndex++;
                }
                else if (cols.Length == 2)
                {
                    string ans = cols[0].Trim().ToUpperInvariant();
                    if (new[] { "A", "B", "C", "D", "E" }.Contains(ans))
                        targetRow.TrueAnswer = ans;

                    targetRow.AchievementString = cols[1].Trim();
                    updatedCount++;
                    listIndex++;
                }
                else if (cols.Length == 1)
                {
                    if (int.TryParse(cols[0].Trim(), out int qNoB))
                    {
                        targetRow.QuestionNoB = qNoB;
                        updatedCount++;
                        listIndex++;
                    }
                }
            }

            TxtStatus.Text = $"Panodan {updatedCount} soru satırı başarıyla aktarıldı.";
        }

        private void BtnCrossMatchB_Click(object sender, RoutedEventArgs e)
        {
            if (QuestionList.Count == 0)
            {
                MessageBox.Show("Lütfen önce A kitapçığı verilerini tabloya yükleyin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!Clipboard.ContainsText())
            {
                MessageBox.Show("Lütfen Excel'den B Kitapçığına ait tabloyu kopyalayın (Ctrl+C).", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var lines = Clipboard.GetText().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return;

            var bBookletItems = new List<(int QuestionNoB, string Section, string Answer, string Achievement)>();
            int autoQuestionNo = 1;

            for (int i = 0; i < lines.Length; i++)
            {
                var cols = lines[i].Split(new[] { '\t', ';' });

                if (i == 0 && cols.Any(c => c.Contains("Soru", StringComparison.OrdinalIgnoreCase) ||
                                            c.Contains("Kazanım", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (cols.Length >= 4)
                {
                    int qNoB = int.TryParse(cols[1].Trim(), out int parsedNo) ? parsedNo : autoQuestionNo;
                    bBookletItems.Add((qNoB, cols[0].Trim(), cols[2].Trim().ToUpperInvariant(), cols[3].Trim()));
                    autoQuestionNo++;
                }
                else if (cols.Length == 3)
                {
                    if (int.TryParse(cols[0].Trim(), out int parsedNo))
                        bBookletItems.Add((parsedNo, "", cols[1].Trim().ToUpperInvariant(), cols[2].Trim()));
                    else
                        bBookletItems.Add((autoQuestionNo, cols[0].Trim(), cols[1].Trim().ToUpperInvariant(), cols[2].Trim()));
                    autoQuestionNo++;
                }
                else if (cols.Length == 2)
                {
                    bBookletItems.Add((autoQuestionNo, "", cols[0].Trim().ToUpperInvariant(), cols[1].Trim()));
                    autoQuestionNo++;
                }
                else if (cols.Length == 1)
                {
                    bBookletItems.Add((autoQuestionNo, "", "", cols[0].Trim()));
                    autoQuestionNo++;
                }
            }

            int matchedCount = 0;
            var usedBNumbers = new HashSet<int>();
            var sectionGroups = QuestionList.GroupBy(q => q.SectionName);

            foreach (var group in sectionGroups)
            {
                int minNo = group.Min(q => q.QuestionNoA);
                int maxNo = group.Max(q => q.QuestionNoA);

                foreach (var qA in group)
                {
                    var match = bBookletItems.FirstOrDefault(b =>
                        b.QuestionNoB >= minNo && b.QuestionNoB <= maxNo &&
                        !usedBNumbers.Contains(b.QuestionNoB) &&
                        string.Equals(b.Achievement, qA.AchievementString, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(b.Answer) || string.Equals(b.Answer, qA.TrueAnswer, StringComparison.OrdinalIgnoreCase)));

                    if (match.QuestionNoB == 0)
                    {
                        match = bBookletItems.FirstOrDefault(b =>
                            b.QuestionNoB >= minNo && b.QuestionNoB <= maxNo &&
                            !usedBNumbers.Contains(b.QuestionNoB) &&
                            string.Equals(b.Achievement, qA.AchievementString, StringComparison.OrdinalIgnoreCase));
                    }

                    if (match.QuestionNoB != 0)
                    {
                        qA.QuestionNoB = match.QuestionNoB;
                        usedBNumbers.Add(match.QuestionNoB);
                        matchedCount++;
                    }
                }
            }

            TxtStatus.Text = $"{matchedCount} soru kazanım çaprazlaması ile otomatik eşleştirildi.";
            MessageBox.Show($"B Kitapçığı listesinden {matchedCount} sorunun karşılığı otomatik bulundu ve eşleştirildi.", "Otomatik Eşleştirme Tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnValidateMatrix_Click(object sender, RoutedEventArgs e)
        {
            if (ValidateBookletMatrix(out string errorMessage))
            {
                TxtStatus.Text = "Doğrulama başarılı: A-B matrisinde çakışma yok.";
                MessageBox.Show("A ve B kitapçığı soru eşleştirmeleri tamamen geçerli. Herhangi bir çakışma veya ders bloğu taşması bulunmadı.", "Matris Doğrulandı", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                TxtStatus.Text = "Matris hatası tespit edildi!";
                MessageBox.Show(errorMessage, "Eşleştirme Hatası", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private bool ValidateBookletMatrix(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (QuestionList.Count == 0)
            {
                errorMessage = "Tabloda kontrol edilecek soru bulunmuyor.";
                return false;
            }

            int totalCount = QuestionList.Count;

            var outOfBounds = QuestionList.FirstOrDefault(q => q.QuestionNoB < 1 || q.QuestionNoB > totalCount);
            if (outOfBounds != null)
            {
                errorMessage = $"A Kitapçığı {outOfBounds.QuestionNoA}. sorunun B karşılığı ({outOfBounds.QuestionNoB}) geçersizdir! Soru numarası 1 ile {totalCount} arasında olmalıdır.";
                return false;
            }

            var duplicateGroup = QuestionList.GroupBy(q => q.QuestionNoB).FirstOrDefault(g => g.Count() > 1);
            if (duplicateGroup != null)
            {
                var conflictingQuestionsA = string.Join(" ve ", duplicateGroup.Select(q => $"{q.QuestionNoA}. soru"));
                errorMessage = $"Çakışma Tespit Edildi!\nB Kitapçığı {duplicateGroup.Key}. soru numarası birden fazla kez ({conflictingQuestionsA} için) kullanılmış.";
                return false;
            }

            var sectionGroups = QuestionList.GroupBy(q => q.SectionName);
            foreach (var group in sectionGroups)
            {
                int minNo = group.Min(q => q.QuestionNoA);
                int maxNo = group.Max(q => q.QuestionNoA);

                var invalidSectionMapping = group.FirstOrDefault(q => q.QuestionNoB < minNo || q.QuestionNoB > maxNo);
                if (invalidSectionMapping != null)
                {
                    errorMessage = $"Ders Bloğu Hatası!\n'{group.Key}' dersine ait A-{invalidSectionMapping.QuestionNoA}. sorunun B karşılığı ({invalidSectionMapping.QuestionNoB}), bu dersin soru aralığı ({minNo}-{maxNo}) dışına çıkmış.";
                    return false;
                }
            }

            return true;
        }

        private void TxtQuestionCount_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = new Regex("[^0-9]+").IsMatch(e.Text);
        }

        private async void BtnSaveExam_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtExamName.Text) || QuestionList.Count == 0)
            {
                MessageBox.Show("Lütfen sınav adını girin ve şablonu yükleyin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!ValidateBookletMatrix(out string validationError))
            {
                MessageBox.Show($"Sınav kaydedilemedi! Lütfen önce kitapçık eşleştirme hatasını düzeltin:\n\n{validationError}", "Doğrulama Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                BtnSaveExam.IsEnabled = false;
                TxtStatus.Text = "Sınav ve kazanımlar API'ye kaydediliyor...";

                var examPayload = new
                {
                    Name = TxtExamName.Text,
                    NumberOfQuestion = QuestionList.Count,
                    ExamDate = DpExamDate.SelectedDate ?? DateTime.Now,
                    Achievements = QuestionList.ToList()
                };

                HttpResponseMessage response = await _httpClient.PostAsJsonAsync("api/Exam", examPayload);

                if (response.IsSuccessStatusCode)
                {
                    TxtStatus.Text = "Kayıt başarılı!";
                    MessageBox.Show("Sınav, kazanımlar ve A-B kitapçık matrisi Azure SQL veri tabanına başarıyla kaydedildi.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string errorDetail = await response.Content.ReadAsStringAsync();
                    TxtStatus.Text = "Hata oluştu.";
                    MessageBox.Show($"API Hatası ({response.StatusCode}):\n{errorDetail}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Bağlantı hatası.";
                MessageBox.Show($"Sunucuya bağlanılamadı:\n{ex.Message}", "Bağlantı Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnSaveExam.IsEnabled = true;
            }
        }
    }
}