using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    // Görüntü işleme metodunun (ProcessOmrSheet) resmi analiz ettikten sonra MainPage ekranına döndürdüğü sonuç paketi.
    public class OmrScanResult
    {
        public string? ReadStudentNo { get; set; }
        public string? ReadBooklet { get; set; }
        public string? ReadAnswers { get; set; }
        public int SuspiciousCount { get; set; }
        public List<string> Warnings { get; set; } = new();
        public byte[] AnnotatedImageBytes { get; set; } = Array.Empty<byte>();
    }
}
