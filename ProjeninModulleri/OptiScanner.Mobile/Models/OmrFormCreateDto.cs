using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    // Okuma ve manuel doğrulama bittiğinde POST: api/OMRForm uç noktasına JSON olarak gönderilecek veri paketi.
    public class OmrFormCreateDto
    {
        public int ExamId { get; set; }
        public int StudentId { get; set; }
        public string BookletType { get; set; } = string.Empty;
        public string MarkedAnswer { get; set; } = string.Empty;
    }
}
