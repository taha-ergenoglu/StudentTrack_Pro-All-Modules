using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;
using System.Linq;

//Neden yapıyoruz?

//Mevcut tarama sonucu sınıfınız (OmrImageProcessor) yalnızca anlık görüntü işleme çıktısını taşır; bir kimliği, yaşam döngüsü durumu ve dosya bağlantısı yoktur.

//Görselin ham veri dizisini doğrudan JSON içine yazmak yerine yalnızca dosya yolunu tutuyoruz. Çünkü her taramanın görüntüsünü metin olarak JSON dosyasına gömmek dosyanın boyutunu hızla büyütür, listeleme ekranını yavaşlatır ve mobil cihazın belleğini gereksiz yere doldurur.

//Üç aşamalı durum yapısı, buluta veri gönderirken yalnızca doğrulanmış (Solved) kayıtların seçilmesini ve aynı kağıdın iki kez gönderilmemesini garanti eder.

namespace OptiScanner.Mobile.Models
{
    public enum ScanStatus
    {
        Pending, // Düzeltme bekleniyor
        Solved,  // Buluta gönderilmeye hazır
        Sync     // Buluta gönderildi
    }

    public class PendingOpticalScan
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public int ExamId { get; set; }
        public string? StudentNo { get; set; }
        public string? BookletType { get; set; } = "A";
        public string? Answers { get; set; }
        public List<string> Warnings { get; set; } = new();
        public int SuspiciousCount { get; set; }
        public DateTime ScanDate { get; set; } = DateTime.Now;
        public ScanStatus SituationStatus { get; set; } = ScanStatus.Pending;
        public string? AnnotatedImagePath { get; set; }

        // Liste ekranında (UI) gösterim ve doğrulama için hesaplanan alanlar (JSON'a yazılmaz)
        [JsonIgnore]
        public bool InvalidStudentNo =>
            string.IsNullOrWhiteSpace(StudentNo) || StudentNo.Length != 5 || !StudentNo.All(char.IsDigit);

        [JsonIgnore]
        public bool InvalidBooklet =>
            BookletType != "A" && BookletType != "B";

        [JsonIgnore]
        public int UnresolvedQuestionCount =>
            string.IsNullOrEmpty(Answers) ? 0 : Answers.Count(c => c == '?');

        [JsonIgnore]
        public bool InvalidAnswers =>
            string.IsNullOrWhiteSpace(Answers) || UnresolvedQuestionCount > 0;

        [JsonIgnore]
        public bool CanBeApproved =>
            !InvalidStudentNo && !InvalidBooklet && !InvalidAnswers;

        [JsonIgnore]
        public string SummaryText =>
            $"Öğrenci: {(string.IsNullOrWhiteSpace(StudentNo) ? "Belirsiz" : StudentNo)} | Kitapçık: {(InvalidBooklet ? "?" : BookletType)} | Şüpheli Soru: {UnresolvedQuestionCount}";

        [JsonIgnore]
        public string DisplayStudentNo =>
            InvalidStudentNo
                ? (string.IsNullOrWhiteSpace(StudentNo) ? "Okunamadı" : $"{StudentNo} (Hatalı)")
                : StudentNo!;

        [JsonIgnore]
        public string DisplayBooklet =>
            InvalidBooklet ? "Belirsiz (?)" : $"{BookletType} Kitapçığı";

        [JsonIgnore]
        public string FormattedScanDate =>
            ScanDate.ToString("dd.MM.yyyy HH:mm");

        [JsonIgnore]
        public string ExamBadgeText =>
            $"Sınav #{ExamId}";

        [JsonIgnore]
        public string IssueBadgeText =>
            UnresolvedQuestionCount > 0
                ? $"{UnresolvedQuestionCount} Şüpheli Şık"
                : (InvalidStudentNo ? "Öğrenci No Hatalı" : "Kitapçık Belirsiz");

        [JsonIgnore]
        public string PrimaryWarningText
        {
            get
            {
                if (Warnings is { Count: > 0 })
                {
                    return Warnings.Count == 1
                        ? Warnings[0]
                        : $"{Warnings[0]} (+{Warnings.Count - 1} uyarı daha)";
                }

                return SummaryText;
            }
        }
    }
}
