using OptiScanner.Mobile.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OptiScanner.Mobile.Services
{
    // Optik tarama sonuçlarını cihazın yerel depolama alanında (JSON dosyası + JPEG görselleri)
    // kalıcı olarak saklayan ve yöneten depolama servisi.
    public class PendingScanStore
    {
        // Tüm tarama kayıtlarının metin halinde saklanacağı "pending_scans.json" dosyasının tam adresi.
        // readonly olduğu için değeri yalnızca yapıcı metot (constructor) içinde bir kez atanabilir.
        private readonly string JsonPath;

        // JSON dosyasının ve her taramaya ait .jpg görsellerinin tutulacağı "PendingScans" alt klasörünün yolu.
        private readonly string FolderPath = "";

        // Aynı anda birden fazla işlemin JSON dosyasını okuyup yazmasını ve dosyanın bozulmasını engelleyen kilit yapısı.
        // (1, 1) parametreleri: Başlangıçta içeri girebilecek işlem sayısı 1, aynı anda çalışabilecek en fazla işlem sayısı 1'dir.
        private readonly SemaphoreSlim _fileLock = new SemaphoreSlim(1, 1);

        // C# listesi ile JSON metni arasındaki dönüşüm kurallarını tutan ayar nesnesi.
        // WriteIndented = true ayarı verileri tek satıra sıkıştırmak yerine alt alta ve girintili yazar (hata ayıklamayı kolaylaştırır).
        // static readonly tanımlanması, uygulamanın her kaydetme işleminde bu ayarı baştan üretmesini önler.
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { WriteIndented = true };

        // Yapıcı Metot (Constructor): Servis uygulamada ilk kez oluşturulduğunda otomatik çalışır.
        // Depolama klasörünün ve JSON dosyasının cihazdaki yollarını hazırlar.
        public PendingScanStore()
        {
            // Uygulamaya özel, dışarıdan erişilemeyen güvenli veri dizini (AppDataDirectory) içine alt klasör yolu oluşturur.
            FolderPath = Path.Combine(FileSystem.AppDataDirectory, "PendingScans");

            // Yol birleştirmek klasörü oluşturmaz; bu satır klasör diskte yoksa fiziksel olarak oluşturur, varsa hiçbir şey yapmaz.
            Directory.CreateDirectory(FolderPath);

            // Kayıtların tutulacağı JSON dosyasının tam yolunu klasör yoluyla birleştirerek belirler.
            JsonPath = Path.Combine(FolderPath, "pending_scans.json");
        }

        // Özel Okuma Yardımcısı: JSON dosyasındaki tüm kayıtları okuyup C# listesine çevirir.
        // Yalnızca bu sınıf içindeki diğer metotlar (kaydetme, listeleme, güncelleme, silme) tarafından çağrılır.
        // Kilitlenme (deadlock) oluşmaması için bu metodun içinde _fileLock kullanılmaz; kilidi bu metodu çağıran public metot alır.
        private async Task<List<PendingOpticalScan>> ReadAllInternalAsync()
        {
            // Uygulama ilk kez açıldığında veya henüz hiç tarama yapılmadığında JSON dosyası diskte bulunmaz.
            // "Dosya bulunamadı" hatası almamak için doğrudan boş bir liste döndürülür.
            if (File.Exists(JsonPath) == false)
            {
                return new List<PendingOpticalScan>();
            }
            else
            {
                // Dosyanın tüm metin içeriğini kullanıcı arayüzünü dondurmadan asenkron olarak okur.
                string fileContent = await File.ReadAllTextAsync(JsonPath);

                // Dosya mevcut fakat içi tamamen boşsa veya sadece boşluk içeriyorsa Deserialize hata verir; bunu önler.
                if (string.IsNullOrWhiteSpace(fileContent))
                {
                    return new List<PendingOpticalScan>();
                }
                else
                {
                    // Okunan JSON metnini _jsonOptions kurallarına göre List<PendingOpticalScan> nesnesine dönüştürür.
                    List<PendingOpticalScan>? processableFileContent = JsonSerializer.Deserialize<List<PendingOpticalScan>>(fileContent, _jsonOptions);

                    // Dosya içeriği null dönerse çağıran metotlarda NullReferenceException oluşmaması için yedek olarak boş liste döndürür.
                    return processableFileContent ?? new List<PendingOpticalScan>();
                }
            }
        }

        // Özel Yazma Yardımcısı: Bellekteki güncel kayıt listesinin tamamını JSON metnine çevirip diske yazar.
        // Kilitlenme oluşmaması için kilit bu metotta değil, bunu çağıran public metotta alınır.
        private async Task WriteAllInternalAsync(List<PendingOpticalScan> pendingOpticalScans)
        {
            // Tüm kayıt listesini girintili JSON metnine dönüştürür.
            string stringConvertedToJSON = JsonSerializer.Serialize(pendingOpticalScans, _jsonOptions);

            // JSON dosyası yoksa oluşturur; varsa eski içeriği tamamen silefr ve güncel listenin tamamını üzerine yazar.
            await File.WriteAllTextAsync(JsonPath, stringConvertedToJSON);
        }

        // Askıya Alma Karar Kuralı: Taranan bir optik formun operatör tarafından manuel kontrol edilip edilmeyeceğine karar verir.
        // static tanımlandığı için sınıfın örneğini oluşturmadan doğrudan sınıf adıyla çağrılabilir.
        // true dönerse formda sorun vardır (Pending), false dönerse form hatasızdır (Solved).
        public static bool NeedsManuelReview(OmrScanResult omrScanResult)
        {
            // Görüntü işlemeden geçerli bir sonuç nesnesi dönmemişse form güvenli tarafta kalmak için incelemeye alınır.
            if (omrScanResult == null)
                return true;

            string studentNo = omrScanResult.ReadStudentNo;
            string answers = omrScanResult.ReadAnswers;

            // Öğrenci numarası boşsa, 5 haneden farklıysa veya okunamayan bir hane ('?') içeriyorsa hatalı kabul edilir.
            bool studentNoParameters = string.IsNullOrWhiteSpace(studentNo) || studentNo.Length != 5 || studentNo.Contains("?");

            // Cevap metni doluysa VE içinde çift işaretleme/belirsiz soru anlamına gelen '?' karakteri varsa hatalı kabul edilir.
            bool answersParameters = !string.IsNullOrEmpty(answers) && answers.Contains("?");

            // Öğrenci no hatalıysa, cevaplarda '?' varsa veya görüntü işleme şüpheli işaret saydıysa manuel kontrol gerekir.
            if (studentNoParameters || answersParameters || omrScanResult.SuspiciousCount > 0)
                return true;
            else
                return false;
        }

        // Kaydetme Metodu: Görüntü işleme motorundan gelen ham tarama sonucunu (OmrScanResult) kalıcı bir kayda dönüştürür,
        // doğrulama görselini diske .jpg olarak kaydeder ve kaydı JSON dosyasındaki listeye güvenli şekilde ekler.
        public async Task<PendingOpticalScan> SaveFromScanResultAsync(OmrScanResult scanResult, int examId)
        {
            // Ham tarama sonucundaki alanları yerel depolama modeline (PendingOpticalScan) aktarır.
            // Null gelebilecek metin alanları için üçlü koşul operatörü (? :) ile güvenli varsayılan değerler atanır.
            var pendingOpticalScan = new PendingOpticalScan()
            {
                ExamId = examId,
                StudentNo = scanResult.ReadStudentNo == null ? string.Empty : scanResult.ReadStudentNo,
                BookletType = scanResult.ReadBooklet == null ? "A" : scanResult.ReadBooklet,
                Answers = scanResult.ReadAnswers == null ? string.Empty : scanResult.ReadAnswers,
                Warnings = scanResult.Warnings,
                SuspiciousCount = scanResult.SuspiciousCount,

                // Karar kuralına göre sorun varsa "Pending" (Askıda), sorun yoksa "Solved" (Buluta Hazır) olarak işaretler.
                SituationStatus = NeedsManuelReview(scanResult) == true ? ScanStatus.Pending : ScanStatus.Solved
            };

            // Doğrulama görseli (çemberler çizilmiş fotoğraf) mevcut ve boş değilse diske ayrı bir .jpg dosyası olarak kaydedilir.
            // Her görsel benzersiz Guid (Id) adıyla yazıldığı için diğer işlemlerle çakışmaz; bu nedenle kilit bloğunun dışında yapılır.
            if (scanResult.AnnotatedImageBytes != null && scanResult.AnnotatedImageBytes.Length > 0)
            {
                string imagePath = Path.Combine(FolderPath, $"{pendingOpticalScan.Id}.jpg");
                await File.WriteAllBytesAsync(imagePath, scanResult.AnnotatedImageBytes);

                // Görselin ham verisini JSON'a gömmek yerine yalnızca diskteki dosya yolu modele yazılır.
                pendingOpticalScan.AnnotatedImagePath = imagePath;
            }

            // JSON dosyasına erişim sırası alır; o anda başka bir metot dosyayı kullanıyorsa bitmesini asenkron olarak bekler.
            await _fileLock.WaitAsync();
            try
            {
                // Mevcut tüm kayıtları dosyadan okur, yeni taramayı listenin sonuna ekler ve güncel listeyi dosyaya geri yazar.
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                list.Add(pendingOpticalScan);
                await WriteAllInternalAsync(list);
            }
            finally
            {
                // try bloğu içinde hata oluşsa bile kilidi mutlaka serbest bırakır; aksi halde sonraki dosya işlemleri süresiz donar.
                _fileLock.Release();
            }

            // Oluşturulan ve diske kaydedilen son kayıt nesnesini çağıran ekrana geri döndürür.
            return pendingOpticalScan;
        }

        //Askıdaki kayıtları getirme
        public async Task<List<PendingOpticalScan>> GetPendingAsync()
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                var pending = list.Where(u => u.SituationStatus == ScanStatus.Pending);
                var sortedByScanDate = pending.OrderByDescending(x => x.ScanDate).ToList();//yeniden eskiye sıralayın (en son okutulan hatalı kağıt listenin en üstünde görünür).
                return sortedByScanDate;
            }
            finally
            {
                _fileLock.Release();
            }
        }

        //Buluta hazır kayıtları getirme
        public async Task<List<PendingOpticalScan>> GetReadyToSyncAsync()
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                var solved = list.Where(u => u.SituationStatus == ScanStatus.Solved);
                var sortedByScanDate = solved.OrderBy(x => x.ScanDate).ToList();//eskiden yeniye sıralayın
                return sortedByScanDate;
            }
            finally
            {
                _fileLock.Release();
            }
        }

        //Kimliğe göre tek kayıt getirme
        public async Task<PendingOpticalScan?> GetByIdAsync(Guid id)//Aranan id listede bulunamazsa metod null döndürür ? bu olasılığ derleyiciye bildirir
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                var takeRegister = list.FirstOrDefault(x => x.Id == id);
                return takeRegister;
            }
            finally
            {
                _fileLock.Release();
            }
        }

        //Mevcut kaydıu güncelleme
        public async Task UpdateAsync(PendingOpticalScan updated)
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                int index = list.FindIndex(x => x.Id == updated.Id);

                if (index != -1)
                {
                    list[index] = updated;
                    await WriteAllInternalAsync(list);
                }

            }
            finally
            {
                _fileLock.Release();
            }
        }

        //Kaydı ve görselini silme
        public async Task DeletAsync(Guid id)
        {
            await _fileLock.WaitAsync();
            try
            {
                List<PendingOpticalScan> list = await ReadAllInternalAsync();
                var target = list.FirstOrDefault(x => x.Id == id);
                if (target != null)
                {
                    if (!string.IsNullOrEmpty(target.AnnotatedImagePath) && File.Exists(target.AnnotatedImagePath))
                    {
                        File.Delete(target.AnnotatedImagePath);
                    }
                    list.Remove(target);
                    await WriteAllInternalAsync(list);
                }
            }
            finally
            {
                _fileLock.Release();
            }
        }












    }
}