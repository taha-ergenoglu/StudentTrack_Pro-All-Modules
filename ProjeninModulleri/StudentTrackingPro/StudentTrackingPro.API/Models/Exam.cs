namespace StudentTrackingPro.API.Models
{
    public class Exam
    {
        public int? Id { get; set; }
        public string? Name{ get; set; }
        public int? NumberOfQuestion { get; set; }
        public DateTime ExamDate { get; set; } = DateTime.Now;//BKT ve DKT algoritmalarının sınavları kronolojik sıraya dizebilmesi için
        public ICollection<Achievement>? Achievements { get; set; }
        public ICollection<OMRForm>? OMRForms { get; set; }
    }
}
