using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    //Optik formdan okunan 4 haneli StudentNo (örneğin "1001") bilgisini veritabanındaki gerçek StudentId (int) değerine çevirmek için seçili kurumun öğrencilerini çekerken kullanacağız:
    internal class StudentItem
    {
        public int Id{ get; set; }
        public int InstutionId{ get; set; }
        public string StudentNo{ get; set; }
        public string NameSurname{ get; set; }
    }
}
