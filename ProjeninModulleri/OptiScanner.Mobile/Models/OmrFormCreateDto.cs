namespace OptiScanner.Mobile.Models
{
    // Okuma ve manuel doğrulama bittiğinde POST: api/OMRForm uç noktasına JSON olarak gönderilecek veri paketi.
    public class OmrFormCreateDto
    {
        public int ExamId { get; set; }
        public int InstitutionId { get; set; }
        public string StudentNo { get; set; } = string.Empty;
        public string BookletType { get; set; } = string.Empty;
        public string MarkedAnswer { get; set; } = string.Empty;
    }
}
