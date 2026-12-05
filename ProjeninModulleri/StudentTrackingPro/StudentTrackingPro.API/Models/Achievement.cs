namespace StudentTrackingPro.API.Models
{
    public class Achievement
    {
        public int Id { get; set; }
        public int ExamId { get; set; }
        public int QuestionNoA { get; set; }
        public int QuestionNoB { get; set; }
        public string? TrueAnswer { get; set; }
        public string? AchievementString { get; set; }
        public double Difficulty { get; set; } = 0;//IRT yapısı için sorunun zorluğunu belirler. Optik okuma işlemlerinden gelen verilere göre bu oran değişir. Eğer öğrencilerin çoğu soruyu doğru cevapladıysa zorluk oranı düşer. Eğer öğrencilerin çoğu soruyu yanlış cevapladıysa zorluk oranı yükselir.
        public double Discrimination { get; set; } = 1.0;//IRT yapısı için sorunun ayırt ediciliğini belirler. Optik okuma işlemlerinden gelen verilere göre bu oran değişir. Eğer öğrencilerin çoğu soruyu doğru cevapladıysa ayırt edicilik oranı düşer. Eğer öğrencilerin çoğu soruyu yanlış cevapladıysa ayırt edicilik oranı yükselir.
        public Exam? Exam { get; set; }
    }
}
