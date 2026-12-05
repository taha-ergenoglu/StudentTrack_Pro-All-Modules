namespace StudentTrackingPro.API.Models
{
    public class Student
    {
        public int Id{ get; set; }
        public int InstitutionId { get; set; }
        public string? StudentNo { get; set; }
        public string? NameSurname { get; set; }
        public Institution? Institution { get; set; }
        public ICollection<OMRForm>? OMRForms { get; set; }
    }
}
