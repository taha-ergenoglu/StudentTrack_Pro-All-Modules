namespace StudentTrackingPro.API.Models
{
    public class Institution
    {
        public int? Id { get; set; }
        public string? Name{ get; set; }
        public ICollection<Student>? Students { get; set; } 
    }
}
