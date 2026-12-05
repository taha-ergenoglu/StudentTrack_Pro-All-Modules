using System;
using System.Collections.Generic;
using System.Text;

namespace OptiScanner.Mobile.Models
{
    //Bu sınıf API ile ilgili değildir; tamamen sizin yazacağınız görüntü işleme metodunun(ProcessOmrSheet) resmi analiz ettikten sonra MainPage ekranına geri döndüreceği sonuç paketidir
    public class OmrScanResult
    {
        
        public string? ReadStudentNo { get; set; }
        public string? ReadBooklet { get; set; }
        public string? ReadAnswers{ get; set; }
        public int SuspiciousCount{ get; set; }//Çift işaretleme veya silik işaretleme tespit edilen toplam şüpheli soru sayısı.
        public List<string> Warnings=new List<string>(); //Hangi sorularda çift veya silik işaretleme olduğunu kullanıcıya sarı uyarı kutusunda(BrdWarning) listelemek için metin listesi
        public byte[] AnnotatedImageBytes = Array.Empty<byte>(); //Okunan şıkların etrafına yeşil, kırmızı veya turuncu doğrulama çemberleri çizildikten sonra JPEG formatına çevrilmiş yeni görüntünün byte dizisi
    }
}
