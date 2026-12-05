# OptiScanner.Mobile - Proje Bağlamı ve Kurallar

## Proje Özeti
OptiScanner.Mobile, OptiCenter sınav analiz platformu için geliştirilen .NET MAUI (C# / XAML) mobil optik form (OMR) okuma uygulamasıdır.
Kullanıcı, 3D stand yardımıyla kameradan veya galeriden optik form okutur; şüpheli/hatalı okunan formlar yerel kuyrukta askıya alınır, manuel olarak doğrulanır ve hatasız kayıtlar ASP.NET API üzerinden buluta aktarılır.

## Teknik Mimari
- Çerçeve: .NET MAUI (hedef: Windows Machine ile hızlı geliştirme/test, nihai hedef: Android)
- Görüntü İşleme: `OmrImageProcessor` (OpenCV tabanlı optik form okuma)
- Yerel Depolama: `PendingScanStore` (`pending_scans.json` ve yerel görsel dosyaları)
- Durum Akışı: `Pending` (manuel inceleme bekleyen) -> `Solved` (gönderime hazır) -> API senkronizasyonu
- Tasarım: Koyu tema (`#121212` arka plan, `#1E1E1E` kartlar)

## İlerleme ve Yol Haritası
Güncel proje durumu, tamamlanan adımlar ve sıradaki görevler için @ROADMAP.md dosyasını incele.

## Çalışma Kuralları
- Derleme ve çalıştırma işlemlerini Visual Studio üzerinden yapıyorum; ben istemedikçe terminalden `dotnet build` çalıştırma.
- Mevcut çalışan `PendingScanStore` ve `OmrImageProcessor` metot imzalarını açıkça istenmedikçe değiştirme.
- Yeni bir sayfa eklendiğinde `MauiProgram.cs` (`AddTransient`) ve `AppShell.xaml.cs` (`Routing.RegisterRoute`) kayıtlarını ekle.
- İstenmeyen yeni NuGet paketleri ekleme, değişiklikleri yalnızca görevle ilgili dosyalarda yap.
- Kod değişikliği yapmadan önce kısa bir plan sun ve tüm açıklamaları Türkçe yaz.