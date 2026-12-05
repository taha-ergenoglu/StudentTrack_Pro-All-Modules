using OptiScanner.Mobile.Models;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OptiScanner.Mobile
{
    /// <summary>
    /// OPTİK-129 (YKS 160 Soru) formatındaki optik cevap kağıtlarını işleyen,
    /// dış siyah çerçeveden perspektif düzeltmesi yapan ve işaretli alanları okuyan sınıf.
    /// </summary>
    public class OmrImageProcessor
    {
        /// <summary>
        /// Kamera veya galeriden gelen ham optik form görüntüsünü işler;
        /// öğrenci numarasını, kitapçık türünü, cevapları ve doğrulama görselini döndürür.
        /// </summary>
        /// <param name="imageStream">Okunacak görüntünün ham veri akışı.</param>
        /// <param name="questionCount">Okunacak toplam soru sayısı (OPTİK-129 için maksimum 160).</param>
        /// <param name="drawDebugGrid">True verilirse taranan tüm baloncuk merkezlerini mavi nokta ile işaretler (kalibrasyon kontrolü için).</param>
        public OmrScanResult ProcessOmrSheet(Stream? imageStream, int questionCount = 160, bool drawDebugGrid = false)
        {
            // 1. HAM GÖRÜNTÜYÜ BELLEĞE YÜKLEME
            // SKBitmap yönetilmeyen bellek kullandığı için 'using' ile tanımlanır.
            using var originalBitmap = SKBitmap.Decode(imageStream);
            if (originalBitmap == null)
                throw new Exception("Görüntü okunamadı.");

            // 2. DIŞ ÇERÇEVE KÖŞE TESPİTİ VE PERSPEKTİF DÜZELTME
            int targetWidth = 1200;
            int targetHeight = 1600;

            // OPTİK-129 formunun dış siyah çerçevesinin 4 köşesini tespit eder.
            SKPoint[] corners = FindFormCorners(originalBitmap);

            // Eğik çekilmiş kağıdı 4 köşeye göre 1200x1600 boyutunda düz bir dikdörtgene dönüştürür.
            using var alignedBitmap = WarpPerspective(originalBitmap, corners, targetWidth, targetHeight);

            // Tüm piksel okumalarını hızlı yapmak için düzleştirilmiş görüntünün piksellerini tek seferde diziye alıyoruz.
            SKColor[] alignedPixels = alignedBitmap.Pixels;

            // 3. GÖRSEL TEYİT TUVALİNİ HAZIRLAMA
            using var annotatedBitmap = alignedBitmap.Copy();
            using var canvas = new SKCanvas(annotatedBitmap);
            var result = new OmrScanResult();

            // =========================================================================
            // 1. BÖLGE: ÖĞRENCİ NUMARASI OKUMA (OPTİK-129: 5 Sütun / Hane, 0-9 Satır)
            // =========================================================================
            StringBuilder studentNoBuilder = new StringBuilder();

            // Dış siyah çerçeve 1200x1600 düzlemine oturtulduğunda Öğrenci No (5 hane) ölçüleri:
            double startX_Stu = 259.0;  // 1. hanenin yatay merkezi
            double startY_Stu = 80.0;   // '0' rakamının dikey merkezi
            double stepX_Stu = 26.75;   // Sütunlar (haneler) arası yatay mesafe
            double stepY_Stu = 24.4;    // Satırlar (0-9) arası dikey mesafe

            for (int col = 0; col < 5; col++)
            {
                List<int> markedDigits = new List<int>();
                int cx = (int)Math.Round(startX_Stu + (col * stepX_Stu));

                for (int row = 0; row < 10; row++)
                {
                    int cy = (int)Math.Round(startY_Stu + (row * stepY_Stu));

                    if (drawDebugGrid)
                        DrawDebugDot(canvas, cx, cy);

                    double fillRatio = CalculateBubbleFillRatio(alignedPixels, targetWidth, targetHeight, cx, cy, 7);

                    if (fillRatio > 0.35)
                    {
                        markedDigits.Add(row);
                    }
                }

                if (markedDigits.Count == 1)
                {
                    int selectedDigit = markedDigits[0];
                    studentNoBuilder.Append(selectedDigit);
                    int markedY = (int)Math.Round(startY_Stu + (selectedDigit * stepY_Stu));
                    DrawMarker(canvas, cx, markedY, 10, SKColors.LimeGreen);
                }
                else if (markedDigits.Count > 1)
                {
                    studentNoBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Öğrenci No {col + 1}. hane: Çift işaretleme tespit edildi.");
                    foreach (int digit in markedDigits)
                    {
                        int markedY = (int)Math.Round(startY_Stu + (digit * stepY_Stu));
                        DrawMarker(canvas, cx, markedY, 10, SKColors.Red);
                    }
                }
                else
                {
                    studentNoBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Öğrenci No {col + 1}. hane okunamadı.");
                }
            }

            result.ReadStudentNo = studentNoBuilder.ToString();

            // =========================================================================
            // 2. BÖLGE: KİTAPÇIK TÜRÜ OKUMA (A / B)
            // =========================================================================
            int bookletA_X = 184, bookletA_Y = 363;
            int bookletB_X = 236, bookletB_Y = 363;

            if (drawDebugGrid)
            {
                DrawDebugDot(canvas, bookletA_X, bookletA_Y);
                DrawDebugDot(canvas, bookletB_X, bookletB_Y);
            }

            double ratioA = CalculateBubbleFillRatio(alignedPixels, targetWidth, targetHeight, bookletA_X, bookletA_Y, 8);
            double ratioB = CalculateBubbleFillRatio(alignedPixels, targetWidth, targetHeight, bookletB_X, bookletB_Y, 8);
            bool isMarkedA = ratioA > 0.35;
            bool isMarkedB = ratioB > 0.35;

            if (isMarkedA && isMarkedB)
            {
                result.ReadBooklet = "?";
                result.Warnings.Add("Kitapçık türünde çift işaretleme tespit edildi.");
                result.SuspiciousCount++;
                DrawMarker(canvas, bookletA_X, bookletA_Y, 11, SKColors.Red);
                DrawMarker(canvas, bookletB_X, bookletB_Y, 11, SKColors.Red);
            }
            else if (isMarkedB)
            {
                result.ReadBooklet = "B";
                DrawMarker(canvas, bookletB_X, bookletB_Y, 11, SKColors.LimeGreen);
            }
            else if (isMarkedA)
            {
                result.ReadBooklet = "A";
                DrawMarker(canvas, bookletA_X, bookletA_Y, 11, SKColors.LimeGreen);
            }
            else
            {
                result.ReadBooklet = "?";
                result.Warnings.Add("Kitapçık türü okunamadı.");
                result.SuspiciousCount++;
            }

            // =========================================================================
            // 3. BÖLGE: CEVAP ŞIKLARINI OKUMA (4 Sütun x 40 Soru = 160 Soru)
            // Sütun 0: Türkçe | Sütun 1: Sosyal | Sütun 2: Matematik | Sütun 3: Fen
            // =========================================================================
            char[] options = { 'A', 'B', 'C', 'D', 'E' };
            StringBuilder answersBuilder = new StringBuilder();

            // OPTİK-129 cevap alanı 1200x1600 koordinat ölçüleri:
            double firstColBaseX = 603.0; // Türkçe 1. soru A şıkkı yatay merkezi
            double colBlockStepX = 153.1; // Ders sütunları arası yatay mesafe
            double firstRowBaseY = 445.0; // 1. soru satırı dikey merkezi
            double rowStepY = 24.95;      // Sorular arası dikey mesafe
            double optionStepX = 24.5;    // A-B-C-D-E şıkları arası yatay mesafe

            int totalToRead = Math.Min(questionCount, 160);

            for (int q = 0; q < totalToRead; q++)
            {
                int subjectCol = q / 40; // 0: Türkçe, 1: Sosyal, 2: Matematik, 3: Fen
                int rowInCol = q % 40;   // Sütun içindeki satır sırası (0 - 39)

                double baseX = firstColBaseX + (subjectCol * colBlockStepX);
                int cy = (int)Math.Round(firstRowBaseY + (rowInCol * rowStepY));

                List<int> markedIndices = new List<int>();
                List<int> suspiciousIndices = new List<int>();

                for (int opt = 0; opt < 5; opt++)
                {
                    int cx = (int)Math.Round(baseX + (opt * optionStepX));

                    if (drawDebugGrid)
                        DrawDebugDot(canvas, cx, cy);

                    double ratio = CalculateBubbleFillRatio(alignedPixels, targetWidth, targetHeight, cx, cy, 7);

                    // %40 üzeri kesin işaretleme, %22 - %40 arası silik/şüpheli işaretleme
                    if (ratio > 0.40)
                        markedIndices.Add(opt);
                    else if (ratio > 0.22)
                        suspiciousIndices.Add(opt);
                }

                // Karar Mekanizması
                if (markedIndices.Count == 1)
                {
                    int chosen = markedIndices[0];
                    answersBuilder.Append(options[chosen]);
                    int cx = (int)Math.Round(baseX + (chosen * optionStepX));
                    DrawMarker(canvas, cx, cy, 9, SKColors.LimeGreen);
                }
                else if (markedIndices.Count > 1)
                {
                    answersBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Soru {q + 1}: Çift işaretleme tespit edildi.");
                    foreach (int idx in markedIndices)
                    {
                        int cx = (int)Math.Round(baseX + (idx * optionStepX));
                        DrawMarker(canvas, cx, cy, 9, SKColors.Red);
                    }
                }
                else if (suspiciousIndices.Count > 0)
                {
                    answersBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Soru {q + 1}: Silik işaretleme tespit edildi.");
                    foreach (int idx in suspiciousIndices)
                    {
                        int cx = (int)Math.Round(baseX + (idx * optionStepX));
                        DrawMarker(canvas, cx, cy, 9, SKColors.Orange);
                    }
                }
                else
                {
                    answersBuilder.Append('_'); // Boş bırakılan soru
                }
            }

            result.ReadAnswers = answersBuilder.ToString();

            // 4. ÇIKTI GÖRSELİNİ JPEG BYTE DİZİSİNE ÇEVİRME
            using var image = SKImage.FromBitmap(annotatedBitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 85);
            result.AnnotatedImageBytes = data.ToArray();

            return result;
        }

        /// <summary>
        /// Doğrulama tuvali üzerinde belirtilen koordinata renkli çember çizer.
        /// </summary>
        private static void DrawMarker(SKCanvas canvas, int x, int y, int radius, SKColor color)
        {
            using var paint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2.5f,
                IsAntialias = true
            };
            canvas.DrawCircle(x, y, radius, paint);
        }

        /// <summary>
        /// Kalibrasyon kontrolü için taranan baloncuk merkezine küçük mavi bir nokta koyar.
        /// </summary>
        private static void DrawDebugDot(SKCanvas canvas, int x, int y)
        {
            using var paint = new SKPaint
            {
                Color = SKColors.Cyan,
                Style = SKPaintStyle.Fill
            };
            canvas.DrawCircle(x, y, 2.5f, paint);
        }

        /// <summary>
        /// Belirtilen dairesel alandaki kurşun kalem karalanma oranını (0.0 - 1.0) hesaplar.
        /// Kırmızı kanal ağırlıklı parlaklık hesabı ile pembe/turuncu form baskısını yok sayar.
        /// </summary>
        private static double CalculateBubbleFillRatio(SKColor[] pixels, int width, int height, int centerX, int centerY, int radius)
        {
            int totalPixels = 0;
            int darkPixels = 0;
            int rSquared = radius * radius;

            for (int y = centerY - radius; y <= centerY + radius; y++)
            {
                if (y < 0 || y >= height)
                    continue;

                int dy = y - centerY;
                int dy2 = dy * dy;
                int rowOffset = y * width;

                for (int x = centerX - radius; x <= centerX + radius; x++)
                {
                    if (x < 0 || x >= width)
                        continue;

                    int dx = x - centerX;
                    if ((dx * dx) + dy2 <= rSquared)
                    {
                        totalPixels++;
                        SKColor pixelColor = pixels[rowOffset + x];

                        // Pembe baskıyı filtrelemek için Red kanalına %70 ağırlık verilir.
                        int brightness = (pixelColor.Red * 700 + pixelColor.Green * 200 + pixelColor.Blue * 100) / 1000;

                        if (brightness < 135)
                        {
                            darkPixels++;
                        }
                    }
                }
            }

            return totalPixels == 0 ? 0 : (double)darkPixels / totalPixels;
        }

        /// <summary>
        /// Görüntünün 4 köşe bölgesinde (1/3'lük dilimler) OPTİK-129 dış siyah çerçevesinin
        /// 4 köşe koordinatını tespit eder.
        /// </summary>
        private static SKPoint[] FindFormCorners(SKBitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            SKColor[] pixels = bmp.Pixels;

            // dirX ve dirY değerleri, köşeden formun içine doğru uzanan siyah çerçeve çizgilerinin yönünü belirtir.
            SKPoint topLeft = FindFrameCorner(pixels, w, h, 0, w / 3, 0, h / 3, 0, 0, 1, 1);
            SKPoint topRight = FindFrameCorner(pixels, w, h, (w * 2) / 3, w, 0, h / 3, w, 0, -1, 1);
            SKPoint bottomLeft = FindFrameCorner(pixels, w, h, 0, w / 3, (h * 2) / 3, h, 0, h, 1, -1);
            SKPoint bottomRight = FindFrameCorner(pixels, w, h, (w * 2) / 3, w, (h * 2) / 3, h, w, h, -1, -1);

            return new[] { topLeft, topRight, bottomLeft, bottomRight };
        }

        /// <summary>
        /// Verilen bölgede hem yatay hem dikey yönde kesintisiz siyah çerçeve koluna sahip olan (L-köşesi)
        /// ve fotoğrafın dış köşesine (refX, refY) en yakın noktayı bulur.
        /// Sol kenardaki zamanlama şeritlerini, kırmızı metinleri ve koyu masa zeminini eler.
        /// </summary>
        private static SKPoint FindFrameCorner(
            SKColor[] pixels, int w, int h,
            int startX, int endX, int startY, int endY,
            int refX, int refY, int dirX, int dirY)
        {
            // Güvenlik (fallback) koordinatı: Çerçeve tespit edilemezse kenar payı kullanılır.
            SKPoint bestPoint = new SKPoint(
                refX == 0 ? w * 0.11f : w * 0.96f,
                refY == 0 ? h * 0.04f : h * 0.94f
            );

            double minDistance = double.MaxValue;

            // Çerçeve kolu kontrol uzunluğu (görüntü genişliğine orantılı, en az 20 piksel)
            int armLen = Math.Max(20, w / 35);
            // Çerçevenin hemen dışındaki beyaz kağıt boşluğunu kontrol mesafesi
            int marginOffset = Math.Max(6, w / 120);

            int minY = Math.Max(marginOffset + 2, startY);
            int maxY = Math.Min(h - marginOffset - 3, endY);
            int minX = Math.Max(marginOffset + 2, startX);
            int maxX = Math.Min(w - marginOffset - 3, endX);

            for (int y = minY; y < maxY; y++)
            {
                // Dikey kol sınır dışına çıkıyorsa bu satırı atla
                int vEnd = y + (dirY * armLen);
                if (vEnd < 2 || vEnd >= h - 2)
                    continue;

                int rowOffset = y * w;

                for (int x = minX; x < maxX; x++)
                {
                    // 1. Noktanın kendisi gerçek siyah mı? (Kırmızı başlıklar ve gri zemin burada elenir)
                    if (!IsBlackPixel(pixels[rowOffset + x]))
                        continue;

                    // Yatay kol sınır dışına çıkıyorsa bu sütunu atla
                    int hEnd = x + (dirX * armLen);
                    if (hEnd < 2 || hEnd >= w - 2)
                        continue;

                    // 2. Koyu masa zeminini elemek için köşenin hemen dışında beyaz kağıt (veya kırmızı üst boşluk) olmalı
                    int outX = x - (dirX * marginOffset);
                    int outY = y - (dirY * marginOffset);
                    if (pixels[outY * w + outX].Red < 130)
                        continue;

                    // 3. Yatay siyah çerçeve kolu kontrolü (hafif eğimleri yakalamak için ±2 piksel dikey toleranslı)
                    int hHits = 0;
                    for (int k = 1; k <= armLen; k++)
                    {
                        int tx = x + (dirX * k);
                        if (HasBlackInVerticalStrip(pixels, w, tx, y, 2))
                            hHits++;
                    }
                    if (hHits < armLen * 0.70)
                        continue;

                    // 4. Dikey siyah çerçeve kolu kontrolü (zamanlama şeritleri burada dikey süreklilik olmadığı için elenir)
                    int vHits = 0;
                    for (int k = 1; k <= armLen; k++)
                    {
                        int ty = y + (dirY * k);
                        if (HasBlackInHorizontalStrip(pixels, w, x, ty, 2))
                            vHits++;
                    }
                    if (vHits < armLen * 0.70)
                        continue;

                    // 5. Tüm koşulları sağlayan L-köşeleri içinden dış köşeye en yakın olanı seç
                    double dx = x - refX;
                    double dy = y - refY;
                    double dist = (dx * dx) + (dy * dy);

                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        bestPoint = new SKPoint(x, y);
                    }
                }
            }

            return bestPoint;
        }

        // Pembe/kırmızı yazıları siyah sanmamak için 3 kanalın tamamının koyu olmasını şart koşar
        private static bool IsBlackPixel(SKColor c) => c.Red < 115 && c.Green < 115 && c.Blue < 115;

        private static bool HasBlackInVerticalStrip(SKColor[] pixels, int w, int x, int y, int tol)
        {
            for (int dy = -tol; dy <= tol; dy++)
            {
                if (IsBlackPixel(pixels[(y + dy) * w + x]))
                    return true;
            }
            return false;
        }

        private static bool HasBlackInHorizontalStrip(SKColor[] pixels, int w, int x, int y, int tol)
        {
            int rowOffset = y * w;
            for (int dx = -tol; dx <= tol; dx++)
            {
                if (IsBlackPixel(pixels[rowOffset + x + dx]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 4 köşe koordinatını kullanarak Ters Eşleme (Inverse Mapping) ve Bilinear İnterpolasyon ile
        /// görüntüyü 1200x1600 boyutunda düz bir dikdörtgene dönüştürür.
        /// Performans için piksel dizisi (SKColor[]) üzerinden doğrudan kopyalama yapar.
        /// </summary>
        private static SKBitmap WarpPerspective(SKBitmap src, SKPoint[] corners, int targetW = 1200, int targetH = 1600)
        {
            int srcW = src.Width;
            int srcH = src.Height;
            SKColor[] srcPixels = src.Pixels;
            SKColor[] dstPixels = new SKColor[targetW * targetH];

            SKPoint tl = corners[0]; // Sol-Üst
            SKPoint tr = corners[1]; // Sağ-Üst
            SKPoint bl = corners[2]; // Sol-Alt
            SKPoint br = corners[3]; // Sağ-Alt

            float invW = 1.0f / (targetW - 1);
            float invH = 1.0f / (targetH - 1);

            for (int y = 0; y < targetH; y++)
            {
                float v = y * invH;
                float oneMinusV = 1.0f - v;
                int dstRowOffset = y * targetW;

                for (int x = 0; x < targetW; x++)
                {
                    float u = x * invW;
                    float oneMinusU = 1.0f - u;

                    // Bilinear İnterpolasyon ile eğik resimdeki gerçek kaynak koordinatını buluyoruz
                    float srcX = (oneMinusU * oneMinusV * tl.X) + (u * oneMinusV * tr.X) + (oneMinusU * v * bl.X) + (u * v * br.X);
                    float srcY = (oneMinusU * oneMinusV * tl.Y) + (u * oneMinusV * tr.Y) + (oneMinusU * v * bl.Y) + (u * v * br.Y);

                    int ix = Math.Clamp((int)srcX, 0, srcW - 1);
                    int iy = Math.Clamp((int)srcY, 0, srcH - 1);

                    dstPixels[dstRowOffset + x] = srcPixels[(iy * srcW) + ix];
                }
            }

            SKBitmap targetImage = new SKBitmap(targetW, targetH);
            targetImage.Pixels = dstPixels;
            return targetImage;
        }
    }
}