# Optik ve Öğrenci Takip Sistemi — Proje Yol Haritası (`ROADMAP.md`)

**Kaynak:** Optik ve Öğrenci Takip Sistemi - Proje Takip Çizelgesi  
**Son Güncelleme:** 11.12.2026  
**Aktif Çalışma Klasörü Kapsamı:** `OptiScanner.Mobile` (.NET MAUI — Aşama 3 yazılım görevleri ve Aşama 6 mobil test/optimizasyon adımları)

> **Ajan Kapsam Kuralı:** Bu yol haritası sistemin tamamını (Backend, Optik Masaüstü, Mobil, AI/IRT/BKT/DKT, Dershane Masaüstü) bağlam olarak içerir. `OptiScanner.Mobile` klasöründe çalışırken yalnızca **Aşama 3** kapsamındaki mobil uygulama görevlerini uygula; diğer modüllere (Aşama 4 masaüstü/Python mikroservisi veya Aşama 5 WinForms) ait kodları bu projeye ekleme.

---

## Genel Durum Özeti

| Aşama | Aşama Adı | Modül | Planlanan Tarih | Durum |
| :---: | :--- | :--- | :--- | :--- |
| 1 | Veri Tabanı ve API Altyapısının Kurulması | Backend & Veri Tabanı | 15.10.2026 – 30.11.2026 | Tamamlandı |
| 2 | Optik Firması Masaüstü Uygulaması 1. Bölüm | Masaüstü Uygulama | 09.11.2026 – 28.12.2026 | Tamamlandı |
| 3 | Optik Mobil Uygulaması ve Donanım Süreci | Mobil & Donanım | 29.12.2026 – 08.03.2027 | **Devam Ediyor (Yazılım Tamam, Donanım Beklemede)** |
| 4 | Yapay Zeka Entegrasyonu ve Analiz Motoru | Yapay Zeka & Analiz | 09.03.2027 – 19.04.2027 | **Devam Ediyor (Aktif — IRT & Optik Değerlendirme Tamam)** |
| 5 | Student Tracking Pro (Dershane Masaüstü Uygulaması) | Dershane Uygulaması | 20.04.2027 – 27.05.2027 | Başlamadı |
| 6 | Uçtan Uca Test ve Hata Ayıklama | Test & Optimizasyon | 28.05.2027 – 09.06.2027 | Başlamadı |
| 7 | Canlıya Alma ve Teslimat | Dağıtım & Teslimat | 10.06.2027 – 15.06.2027 | Başlamadı |

---

## Aktif Aşama Detayı — Aşama 3: `OptiScanner.Mobile` Teknik İlerleme

### 3.1. Tamamlanan Alt Adımlar (Mevcut Çalışan Durum)
- [x] .NET MAUI proje altyapısı, çoklu hedef (`net10.0-windows10.0.19041.0` / `net10.0-android`) ve Windows Machine test ortamı yapılandırıldı.
- [x] `PendingScanStore` ile JSON tabanlı (`pending_scans.json`) kalıcı yerel kuyruk ve `Pending` / `Solved` durum yönetimi kuruldu.
- [x] `MauiProgram.cs` üzerinde bağımlılık enjeksiyonu (`PendingScanStore` singleton, `MainPage` transient) doğrulandı.
- [x] `MainPage` yerel kuyruk sayaçları (`Askıda`, `Gönderime Hazır`), `OnAppearing` yenilemesi ve simülasyon kaydı test edildi.
- [x] `OmrImageProcessor`, modeller (`ExamItem`, `Institution`, `OmrFormCreateDto`, `OmrScanResult`, `PendingOpticalScan`, `StudentItem`), `PendingScanStore` ve `MainPage.xaml.cs` kodlarındaki temel hata ve tutarsızlıklar giderildi.

### 3.2. Devam Eden ve Sıradaki Mobil İş Paketleri (Öncelik Sırasıyla)

#### Paket A — Görüntü İşleme ve Okuma Algoritması (Çizelge: Devam Ediyor | Plan: 13.01.2027 – 14.02.2027)
- [ ] `OmrImageProcessor` (OpenCV) üzerinden gerçek optik form görüntülerinde `Kurum ID`, `Öğrenci No` (5 hane), `Kitapçık Türü` ve cevap şıklarının kararlı biçimde okunmasının doğrulanması.
- [ ] Galeri ve kamera akışında işaretlenmiş önizleme görselinin (`.jpg`) yerel dizine kaydedilmesi ve şüpheli/okunamayan alanların (`?`) doğru raporlanması.

#### Paket B — Manuel Müdahale / Askıda Kalanlar Ekranları (Çizelge: Tamamlandı | Plan: 15.02.2027 – 26.02.2027)
- [x] **Adım B1 (`PendingScansPage`):** Çoklu seçim, toplu/tekli onaylı silme, `MauiProgram.cs` ve `AppShell.xaml.cs` kayıtları tamamlandı.
- [x] **Adım B2 (`ManualReviewPage`):** Yakınlaştırılabilir görsel, canlı doğrulama, kullanıcı onaylı kaydetme ve soft tema tamamlandı.

#### Paket C — Ham Verilerin Bulut Veri Tabanına İletilmesi (Çizelge: Tamamlandı | Plan: 27.02.2027 – 08.03.2027)
- [x] Kurum (`GET: api/Institution`), sınav (`GET: api/Exam`) ve öğrenci (`GET: api/Student/institution/{id}`) listelerinin `StudentTrackingApiService` üzerinden çekilip `MainPage` seçim kutularına bağlanması.
- [x] `ScanStatus.Solved` durumundaki kayıtların `OmrSyncService` ile `OmrFormCreateDto` yapısına dönüştürülerek toplu halde `POST: api/OMRForm` ucuna aktarılması.
- [x] Başarıyla gönderilen kayıtların yerel kuyruktan ve `.jpg` dosyasından temizlenmesi; ağ/öğrenci hatasında kuyrukta korunması.

#### Paket D — Otonom Kağıt Beslemeli Donanım ve Saha Kalibrasyonu (Çizelge: Başlamadı | Plan: 29.12.2026 – 12.01.2027)
- [ ] 3D yazıcı ile telefon standı, kağıt tepsisi ve silindirli otomatik besleme gövdesinin üretilmesi.
- [ ] Kağıt çekme motoru, sürücü devresi, kağıt konum sensörü (IR) ve sabit LED aydınlatma devresinin kurulması.
- [ ] Mikrodenetleyici üzerinde yerel Wi-Fi (HTTP) veya Bluetooth (BLE) tetikleme uç noktasının (`feed-next` / `status`) yazılması.
- [ ] `OptiScanner.Mobile` içine otonom tarama döngüsü eklenmesi: form okuma tamamlandığında donanıma sinyal gönderilmesi, yeni kağıdın yerleştiği onaylanınca otomatik olarak sonraki karenin işlenmesi.
- [ ] Sabit kamera mesafesi ve ışık koşulları altında Android cihazda `OmrImageProcessor` eşik değerlerinin kalibre edilmesi.
---

## Tüm Proje Aşamaları (Proje Takip Çizelgesi Tam Listesi)

### Aşama 1: Veri Tabanı ve API Altyapısının Kurulması (`Backend & Veri Tabanı`) — Tamamlandı
- [x] Bulut SQL (Cloud SQL) sunucusunun yapılandırılması. *(Plan: 15.10.2026 – 30.11.2026 | Tamamlandı: 12.10.2026)*
- [x] Gerekli tabloların oluşturulması: `Kurumlar`, `Öğrenciler`, `Sınavlar`, `Sınav_Kazanımları`, `Optik_Veriler`, `AI_Analizleri`. *(Plan: 15.10.2026 – 30.11.2026 | Tamamlandı: 13.10.2026)*
- [x] Öğrenci kimlik doğrulamasının `Kurum ID` ve `Öğrenci Numarası` kombinasyonu üzerinden çalışacak şekilde ayarlanması. *(Plan: 15.10.2026 – 30.11.2026 | Tamamlandı: 17.10.2026)*
- [x] Uygulamaların veri tabanıyla güvenli iletişim kurmasını sağlayacak REST API (ASP.NET Core Web API) uç noktalarının yazılması. *(Plan & Gerçekleşen: 17.10.2026)*
- [x] IRT modeli için `Questions` (Sorular) tablosunun "Sıfır Başlangıç" (`Difficulty = 0`) mantığıyla Entity Framework'e eklenmesi. *(Plan: 10.11.2026 – 15.11.2026 | Gerçekleşen: 11.11.2026 — Sıfır başlangıç kalibrasyon altyapısı)*

### Aşama 2: Optik Firması Masaüstü Uygulaması 1. Bölüm (`Masaüstü Uygulama`) — Tamamlandı
- [x] Uygulama arayüzünün oluşturulması ve sınav türüne (TYT, AYT, KPSS vb.) göre şablonların eklenmesi. *(Plan: 09.11.2026 – 20.11.2026 | Gerçekleşen: 12.11.2026)*
- [x] Soru adedi, sınav adı ve kitapçık türlerinin girileceği ekranların kodlanması. *(Plan: 21.11.2026 – 30.11.2026 | Gerçekleşen: 12.11.2026)*
- [x] A kitapçığının kazanım ve doğru cevap verileri girildiğinde, B kitapçığının eşleşmesini otomatik yapan haritalama matrisinin yazılması. *(Plan: 01.12.2026 – 16.12.2026 | Gerçekleşen: 12.11.2026)*
- [x] Girilen sınav verilerinin API aracılığıyla bulut veri tabanına kaydedilmesi. *(Plan: 17.12.2026 – 28.12.2026 | Gerçekleşen: 12.11.2026)*

### Aşama 3: Optik Mobil Uygulaması ve Donanım Süreci (`Mobil & Donanım`) — Devam Ediyor
- [ ] 3D yazıcı ile telefon standının donanımsal üretiminin tamamlanması ve kamera mesafesi/ışık kalibrasyonunun yapılması. *(Plan: 29.12.2026 – 12.01.2027 | Durum: Başlamadı)*
- [~] Mobil uygulamanın görüntü işleme (OpenCV) kütüphaneleriyle optik formdaki `Kurum ID`, `Öğrenci No` ve cevap şıklarını okuyacak algoritmasının yazılması. *(Plan: 13.01.2027 – 14.02.2027 | Durum: Devam Ediyor)*
- [~] Görüntü kalitesi kaynaklı okunamayan veya hatalı kağıtlar için uygulamanın içine "Manuel Müdahale (Askıda Kalanlar)" ekranının eklenmesi. *(Plan: 15.02.2027 – 26.02.2027 | Durum: Başlamadı)*
- [ ] Mobil uygulamadan okunan ham verilerin bulut veri tabanına iletilmesi. *(Plan: 27.02.2027 – 08.03.2027 | Durum: Başlamadı)*

### Aşama 4: Yapay Zeka Entegrasyonu ve Analiz Motoru (`Yapay Zeka & Analiz`) — Devam Ediyor
- [ ] Yapay zeka servisi (Google Gemini) API bağlantısının kurulması ve öğrenci bazlı analiz raporlarının üretilmesi. *(Mimari Karar — 11.12.2026: Gemini AI entegrasyonu `OptiCenter` optik okuma merkezinden kaldırılarak Aşama 5 kapsamındaki dershane uygulaması `Student Tracking Pro` tarafına taşındı.)*
- [x] IRT (Madde Tepki Kuramı) otomatik zorluk kalibrasyon algoritmasının C# üzerinde kurgulanması *(Öğrenci yanıtlarına göre dinamik zorluk $b$, ayırt edicilik $a$ ve $\theta$ yetenek tespiti)*. *(Gerçekleşen: 07.12.2026 — `ExamEvaluationAndIrtService` + `AnalysisController`)*
- [x] Veri tabanındaki ham optik cevaplar ile sınav kazanımlarının karşılaştırılarak doğru/yanlış ve boşların tespit edilmesi. *(Gerçekleşen: 07.12.2026 — A/B kitapçık matrisi eşleştirme ve `OptiCenter` sonuç ekranı)*
- [ ] BKT (Bayes Bilgi İzleme) algoritmasının zaman serisi analizi için sisteme entegre edilmesi *(Öğrenme, Unutma ve Tahmin parametreleri — Plan: `Student Tracking Pro` arayüz tasarımından sonra, 10.05.2027 – 17.05.2027)*.
- [ ] Öğrencinin geçmiş sınav eksiklerinin veri tabanından çekilmesi. *(Plan: 25.03.2027 – 31.03.2027)*
- [ ] DKT (Derin Bilgi İzleme) için Python (PyTorch/TensorFlow) tabanlı mikroservis altyapısının kurulması *(Gelecek sınav başarısı tahmini ve API entegrasyonu — Plan: `Student Tracking Pro` arayüz tasarımından sonra, 18.05.2027 – 25.05.2027)*.
- [ ] Öğrenci adı yerine anonimleştirilmiş kimlikler kullanılarak hazırlanan verilerin AI servisine gönderilmesini sağlayan prompt algoritmasının yazılması (`Student Tracking Pro` / API). *(Plan: 01.04.2027 – 12.04.2027)*
- [ ] AI servisinden dönen analiz sonucunun `AI_Analizleri` tablosuna kaydedilmesi. *(Plan: 13.04.2027 – 19.04.2027)*

### Aşama 5: Student Tracking Pro — Dershane Masaüstü Uygulaması (`Dershane Uygulaması`) — Başlamadı
- [ ] Dershane yöneticisi veya öğretmeni için `Kurum ID` bazlı filtreleme yapan giriş (Login) ekranının kodlanması. *(Plan: 20.04.2027 – 26.04.2027)*
- [ ] Kuruma öğrenci ekleme (tekli kayıt ve Excel/panodan `[Öğrenci No | Ad Soyad]` toplu öğrenci yapıştırma) ile öğrenci yönetim modülünün eklenmesi. *(Mimari Karar — 11.12.2026, Seçenek B: Öğrenci kayıt ve toplu aktarım işlemleri `OptiCenter`'dan kaldırılarak `Student Tracking Pro` kapsamına taşındı; `OptiCenter` tarafında yalnızca Kurum Yönetimi bırakıldı.)*
- [ ] Öğrenci listesinin, geçmiş sınav sonuçlarının ve Google Gemini yapay zeka analizlerinin üretilip görüntüleneceği ekranların tasarlanması. *(Plan: 27.04.2027 – 09.05.2027)*
- [ ] Öğretmenin analiz sonuçlarına bakarak arayüz üzerinden manuel veya otomatik ödev ataması yapacağı modülün eklenmesi. *(Plan: 10.05.2027 – 19.05.2027)*
- [ ] Oluşturulan ödevin ve karne sonucunun WhatsApp API veya WhatsApp Web formatı kullanılarak veliye iletilmesini sağlayan butonun kodlanması. *(Plan: 20.05.2027 – 27.05.2027)*

### Aşama 6: Uçtan Uca Test ve Hata Ayıklama (`Test & Optimizasyon`) — Başlamadı
- [ ] Üç uygulamanın eş zamanlı test edilmesi (Sahte sınav oluşturma, kağıt okutma, analiz üretme ve dershane uygulamasından kontrol etme). *(Plan: 28.05.2027 – 03.06.2027)*
- [ ] Görüntü işleme hızının ve API yanıt sürelerinin optimize edilmesi. *(Plan: 02.06.2027 – 07.06.2027)*
- [ ] Tespit edilen yazılım hatalarının giderilmesi. *(Plan: 04.06.2027 – 09.06.2027)*

### Aşama 7: Canlıya Alma ve Teslimat (`Dağıtım & Teslimat`) — Başlamadı
- [ ] Son güvenlik kontrollerinin yapılması. *(Plan: 10.06.2027 – 12.06.2027)*
- [ ] Haziran ayının 2. haftasında projenin son sürümünün çalışır halde teslim edilmesi. *(Plan: 12.06.2027 – 15.06.2027)*