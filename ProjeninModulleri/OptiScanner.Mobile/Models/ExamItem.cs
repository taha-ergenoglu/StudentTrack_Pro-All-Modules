using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    // API'deki GET: api/Exam uç noktasından gelen sınavları PckExam kontrolüne bağlamak ve soru sayısını görüntü işlemeye bildirmek için kullanılır.
    public class ExamItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int NumberOfQuestion { get; set; }
    }
}
