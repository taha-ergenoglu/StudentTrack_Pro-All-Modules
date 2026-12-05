namespace StudentTrackingPro.API.Models
{
    public class OMRForm
    {
        public int? Id{ get; set; }
        public int? StudentId{ get; set; }
        public int? ExamId{ get; set; }

        public string? BookletType { get; set; }
        public string?  MarkedAnswer{ get; set; }

        public Student? Student { get; set; }
        public Exam? Exam { get; set; }
        public Analysis? Analysis { get; set; }
    }
}
