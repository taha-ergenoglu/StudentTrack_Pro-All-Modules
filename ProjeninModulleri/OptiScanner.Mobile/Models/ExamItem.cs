using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    //API'deki GET: api/Exam uç noktasından gelen sınavları PckExam kontrolüne bağlamak ve seçilen sınavın kaç soruluk olduğunu görüntü işleme motoruna bildirmek için kullanacağız:
    internal class ExamItem
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int NumberOfQuestion { get; set; }
    }
}
