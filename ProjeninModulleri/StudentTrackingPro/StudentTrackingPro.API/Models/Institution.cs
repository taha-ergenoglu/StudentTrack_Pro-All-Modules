using System.Text.Json.Serialization;

namespace StudentTrackingPro.API.Models
{
    public class Institution
    {
        public int? Id { get; set; }
        public string? Name{ get; set; }

        [JsonIgnore]
        public string? Password { get; set; }

        public bool MustChangePassword { get; set; } = true;

        public ICollection<Student>? Students { get; set; } 
    }
}
