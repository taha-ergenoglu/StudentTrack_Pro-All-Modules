using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    // Optik formdan okunan 5 haneli StudentNo bilgisini veritabanındaki gerçek StudentId değerine çevirmek için kullanılır.
    public class StudentItem
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string StudentNo { get; set; } = string.Empty;
        public string NameSurname { get; set; } = string.Empty;
    }
}
