using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    //Okuma ve manuel doğrulama bittiğinde POST: api/OMRForm uç noktasına JSON olarak göndereceğimiz pakettir
    internal class OmrFormCreateDto
    {
        public int ExamId{ get; set; }
        public int StudentId{ get; set; }
        public string BookletType{ get; set; }
        public string MarkedAnswer{ get; set; }
    }
}
