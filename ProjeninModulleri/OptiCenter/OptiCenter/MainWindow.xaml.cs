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

namespace OptiCenter
{
    // Kurum ve Öğrenci API Modelleri
    public class InstitutionDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class StudentDto
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string StudentNo { get; set; } = string.Empty;
        public string NameSurname { get; set; } = string.Empty;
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
        public ObservableCollection<StudentDto> StudentList { get; set; } = new ObservableCollection<StudentDto>();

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

            CmbInstitutions.ItemsSource = InstitutionList;
            DgStudents.ItemsSource = StudentList;
        }

        // =========================================================================
        // SOL MENÜ NAVİGASYON GEÇİŞLERİ
        // =========================================================================
        private void BtnNavExam_Click(object sender, RoutedEventArgs e)
        {
            ViewExamCreation.Visibility = Visibility.Visible;
            ViewInstitutionStudent.Visibility = Visibility.Collapsed;
        }

        private async void BtnNavInstitution_Click(object sender, RoutedEventArgs e)
        {
            ViewExamCreation.Visibility = Visibility.Collapsed;
            ViewInstitutionStudent.Visibility = Visibility.Visible;
            await LoadInstitutionsAsync();
        }

        // =========================================================================
        // EKRAN 2: KURUM VE ÖĞRENCİ YÖNETİMİ METOTLARI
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

                if (institutions != null)
                {
                    int? previousSelectedId = CmbInstitutions.SelectedValue as int?;
                    InstitutionList.Clear();
                    foreach (var inst in institutions)
                        InstitutionList.Add(inst);

                    if (previousSelectedId.HasValue && InstitutionList.Any(i => i.Id == previousSelectedId.Value))
                        CmbInstitutions.SelectedValue = previousSelectedId.Value;
                    else if (InstitutionList.Count > 0)
                        CmbInstitutions.SelectedIndex = 0;
                }
                TxtInstStatus.Text = $"{InstitutionList.Count} kurum listelendi.";
            }
            catch (Exception ex)
            {
                TxtInstStatus.Text = "Kurumlar yüklenemedi.";
                MessageBox.Show($"Kurum listesi alınırken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void CmbInstitutions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbInstitutions.SelectedItem is InstitutionDto selectedInst)
            {
                TxtStudentListHeader.Text = $"{selectedInst.Name} - Kayıtlı Öğrenciler";
                await LoadStudentsByInstitutionAsync(selectedInst.Id);
            }
        }

        private async Task LoadStudentsByInstitutionAsync(int institutionId)
        {
            try
            {
                var students = await _httpClient.GetFromJsonAsync<List<StudentDto>>($"api/Student/institution/{institutionId}");
                StudentList.Clear();
                if (students != null)
                {
                    foreach (var st in students)
                        StudentList.Add(st);
                }
                TxtInstStatus.Text = $"Seçili kurumda {StudentList.Count} öğrenci bulundu.";
            }
            catch (Exception ex)
            {
                TxtInstStatus.Text = "Öğrenci listesi alınamadı.";
                MessageBox.Show($"Öğrenciler yüklenirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    TxtInstitutionName.Text = string.Empty;
                    await LoadInstitutionsAsync();
                    CmbInstitutions.SelectedIndex = InstitutionList.Count - 1;
                    MessageBox.Show("Kurum başarıyla eklendi.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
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

        private async void BtnAddStudent_Click(object sender, RoutedEventArgs e)
        {
            if (CmbInstitutions.SelectedItem is not InstitutionDto selectedInst)
            {
                MessageBox.Show("Lütfen önce bir kurum seçiniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtStudentNo.Text) || string.IsNullOrWhiteSpace(TxtStudentName.Text))
            {
                MessageBox.Show("Lütfen öğrenci numarası ve ad soyad bilgilerini eksiksiz giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                BtnAddStudent.IsEnabled = false;
                var payload = new
                {
                    InstitutionId = selectedInst.Id,
                    StudentNo = TxtStudentNo.Text.Trim(),
                    NameSurname = TxtStudentName.Text.Trim()
                };

                var response = await _httpClient.PostAsJsonAsync("api/Student", payload);

                if (response.IsSuccessStatusCode)
                {
                    TxtStudentNo.Text = string.Empty;
                    TxtStudentName.Text = string.Empty;
                    await LoadStudentsByInstitutionAsync(selectedInst.Id);
                    TxtInstStatus.Text = "Öğrenci başarıyla eklendi.";
                }
                else
                {
                    string err = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"Öğrenci eklenemedi:\n{err}", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bağlantı hatası:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnAddStudent.IsEnabled = true;
            }
        }

        // EXCEL / PANODAN TOPLU ÖĞRENCİ EKLEME ([Öğrenci No] | [Ad Soyad])
        private async void BtnPasteStudentsExcel_Click(object sender, RoutedEventArgs e)
        {
            if (CmbInstitutions.SelectedItem is not InstitutionDto selectedInst)
            {
                MessageBox.Show("Lütfen önce öğrencilerin ekleneceği kurumu seçiniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!Clipboard.ContainsText())
            {
                MessageBox.Show("Panoda metin bulunamadı. Lütfen Excel'den [Öğrenci No | Ad Soyad] sütunlarını kopyalayın.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var lines = Clipboard.GetText().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            int addedCount = 0;
            int skippedCount = 0;

            BtnPasteStudentsExcel.IsEnabled = false;
            TxtInstStatus.Text = "Toplu öğrenci aktarımı yapılıyor...";

            for (int i = 0; i < lines.Length; i++)
            {
                var cols = lines[i].Split(new[] { '\t', ';' });
                if (cols.Length < 2) continue;

                string stNo = cols[0].Trim();
                string stName = cols[1].Trim();

                // Başlık satırını atla
                if (i == 0 && (string.IsNullOrWhiteSpace(stNo) || !stNo.All(char.IsDigit)))
                    continue;

                if (string.IsNullOrWhiteSpace(stNo) || string.IsNullOrWhiteSpace(stName))
                {
                    skippedCount++;
                    continue;
                }

                var payload = new
                {
                    InstitutionId = selectedInst.Id,
                    StudentNo = stNo,
                    NameSurname = stName
                };

                var response = await _httpClient.PostAsJsonAsync("api/Student", payload);
                if (response.IsSuccessStatusCode)
                    addedCount++;
                else
                    skippedCount++;
            }

            await LoadStudentsByInstitutionAsync(selectedInst.Id);
            BtnPasteStudentsExcel.IsEnabled = true;
            TxtInstStatus.Text = $"Toplu aktarım tamamlandı: {addedCount} eklendi, {skippedCount} atlandı (mükerrer/hatalı).";
            MessageBox.Show($"{addedCount} öğrenci başarıyla eklendi.\n{skippedCount} öğrenci (zaten mevcut olduğu veya hatalı formatta olduğu için) atlandı.", "Toplu Aktarım Sonucu", MessageBoxButton.OK, MessageBoxImage.Information);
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