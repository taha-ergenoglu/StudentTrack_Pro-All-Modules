using OptiScanner.Mobile.Models;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace OptiScanner.Mobile
{
    /// <summary>
    /// OPTİK-129 (YKS 160 Soru) formatındaki optik cevap kağıtlarını işleyen;
    /// kağıt izolasyonu, 4 kenar RANSAC köşe tespiti, gerçek 3x3 Homografi perspektif düzeltmesi
    /// ve yerel adaptif ışık/gölge eşiği ile işaretli alanları okuyan sınıf.
    /// </summary>
    public class OmrImageProcessor
    {
        private const int TargetWidth = 1200;
        private const int TargetHeight = 1600;

        // OPTİK-129 (1200x1600 düzeltilmiş düzlem) kalibre edilmiş koordinat sabitleri
        private const double StudentNoStartX = 265.0;
        private const double StudentNoStartY = 96.5;
        private const double StudentNoStepX = 25.8;
        private const double StudentNoStepY = 23.55;

        private const int BookletA_X = 185;
        private const int BookletA_Y = 378;
        private const int BookletB_X = 237;
        private const int BookletB_Y = 378;

        private const double AnswerFirstColBaseX = 602.5;
        private const double AnswerColBlockStepX = 155.5;
        private const double AnswerFirstRowBaseY = 460.5;
        private const double AnswerRowStepY = 24.48;
        private const double AnswerOptionStepX = 24.75;

        // Kağıt kavisinden kaynaklanan ±3 px mikro kaymaları tolere eden 9 noktalı arama ızgarası
        private static readonly (int dx, int dy)[] MicroAlignmentOffsets =
        {
            (0, 0), (-3, 0), (3, 0), (0, -3), (0, 3), (-3, -3), (3, -3), (-3, 3), (3, 3)
        };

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
            using var originalBitmap = SKBitmap.Decode(imageStream);
            if (originalBitmap == null)
                throw new Exception("Görüntü okunamadı.");

            // 2. KAĞIT İZOLASYONU, 4 KENAR RANSAC KÖŞE TESPİTİ VE 3x3 HOMOGRAFİ DÜZELTMESİ
            SKPoint[] corners = FindFormCorners(originalBitmap);
            using var alignedBitmap = WarpPerspective(originalBitmap, corners, TargetWidth, TargetHeight);
            SKColor[] alignedPixels = alignedBitmap.Pixels;

            // 3. GÖRSEL TEYİT TUVALİNİ HAZIRLAMA
            using var annotatedBitmap = alignedBitmap.Copy();
            using var canvas = new SKCanvas(annotatedBitmap);
            var result = new OmrScanResult();

            // =========================================================================
            // 1. BÖLGE: ÖĞRENCİ NUMARASI OKUMA (OPTİK-129: 5 Sütun / Hane, 0-9 Satır)
            // =========================================================================
            StringBuilder studentNoBuilder = new StringBuilder();

            for (int col = 0; col < 5; col++)
            {
                List<int> markedDigits = new List<int>();
                int cx = (int)Math.Round(StudentNoStartX + (col * StudentNoStepX));

                for (int row = 0; row < 10; row++)
                {
                    int cy = (int)Math.Round(StudentNoStartY + (row * StudentNoStepY));

                    if (drawDebugGrid)
                        DrawDebugDot(canvas, cx, cy);

                    double fillRatio = CalculateBubbleFillRatio(alignedPixels, TargetWidth, TargetHeight, cx, cy, 6);
                    if (fillRatio > 0.35)
                        markedDigits.Add(row);
                }

                if (markedDigits.Count == 1)
                {
                    int selectedDigit = markedDigits[0];
                    studentNoBuilder.Append(selectedDigit);
                    int markedY = (int)Math.Round(StudentNoStartY + (selectedDigit * StudentNoStepY));
                    DrawMarker(canvas, cx, markedY, 10, SKColors.LimeGreen);
                }
                else if (markedDigits.Count > 1)
                {
                    studentNoBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Öğrenci No {col + 1}. hane: Çift işaretleme tespit edildi.");
                    foreach (int digit in markedDigits)
                    {
                        int markedY = (int)Math.Round(StudentNoStartY + (digit * StudentNoStepY));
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
            if (drawDebugGrid)
            {
                DrawDebugDot(canvas, BookletA_X, BookletA_Y);
                DrawDebugDot(canvas, BookletB_X, BookletB_Y);
            }

            double ratioA = CalculateBubbleFillRatio(alignedPixels, TargetWidth, TargetHeight, BookletA_X, BookletA_Y, 7);
            double ratioB = CalculateBubbleFillRatio(alignedPixels, TargetWidth, TargetHeight, BookletB_X, BookletB_Y, 7);
            bool isMarkedA = ratioA > 0.35;
            bool isMarkedB = ratioB > 0.35;

            if (isMarkedA && isMarkedB)
            {
                result.ReadBooklet = "?";
                result.Warnings.Add("Kitapçık türünde çift işaretleme tespit edildi.");
                result.SuspiciousCount++;
                DrawMarker(canvas, BookletA_X, BookletA_Y, 11, SKColors.Red);
                DrawMarker(canvas, BookletB_X, BookletB_Y, 11, SKColors.Red);
            }
            else if (isMarkedB)
            {
                result.ReadBooklet = "B";
                DrawMarker(canvas, BookletB_X, BookletB_Y, 11, SKColors.LimeGreen);
            }
            else if (isMarkedA)
            {
                result.ReadBooklet = "A";
                DrawMarker(canvas, BookletA_X, BookletA_Y, 11, SKColors.LimeGreen);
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
            int totalToRead = Math.Min(questionCount, 160);

            for (int q = 0; q < totalToRead; q++)
            {
                int subjectCol = q / 40;
                int rowInCol = q % 40;

                double baseX = AnswerFirstColBaseX + (subjectCol * AnswerColBlockStepX);
                int cy = (int)Math.Round(AnswerFirstRowBaseY + (rowInCol * AnswerRowStepY));

                List<int> markedIndices = new List<int>();
                List<int> suspiciousIndices = new List<int>();

                for (int opt = 0; opt < 5; opt++)
                {
                    int cx = (int)Math.Round(baseX + (opt * AnswerOptionStepX));

                    if (drawDebugGrid)
                        DrawDebugDot(canvas, cx, cy);

                    double ratio = CalculateBubbleFillRatio(alignedPixels, TargetWidth, TargetHeight, cx, cy, 6);

                    // %36 üzeri kesin işaretleme, %24 - %36 arası silik/şüpheli işaretleme
                    if (ratio > 0.36)
                        markedIndices.Add(opt);
                    else if (ratio > 0.24)
                        suspiciousIndices.Add(opt);
                }

                if (markedIndices.Count == 1)
                {
                    int chosen = markedIndices[0];
                    answersBuilder.Append(options[chosen]);
                    int cx = (int)Math.Round(baseX + (chosen * AnswerOptionStepX));
                    DrawMarker(canvas, cx, cy, 9, SKColors.LimeGreen);
                }
                else if (markedIndices.Count > 1)
                {
                    answersBuilder.Append('?');
                    result.SuspiciousCount++;
                    result.Warnings.Add($"Soru {q + 1}: Çift işaretleme tespit edildi.");
                    foreach (int idx in markedIndices)
                    {
                        int cx = (int)Math.Round(baseX + (idx * AnswerOptionStepX));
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
                        int cx = (int)Math.Round(baseX + (idx * AnswerOptionStepX));
                        DrawMarker(canvas, cx, cy, 9, SKColors.Orange);
                    }
                }
                else
                {
                    answersBuilder.Append('_');
                }
            }

            result.ReadAnswers = answersBuilder.ToString();

            // 4. ÇIKTI GÖRSELİNİ JPEG BYTE DİZİSİNE ÇEVİRME
            using var image = SKImage.FromBitmap(annotatedBitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 85);
            result.AnnotatedImageBytes = data.ToArray();

            return result;
        }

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
        /// Baloncuğun çevresindeki küçük halkadan yerel kağıt parlaklığını ölçer ve
        /// ±3 px mikro-hizalama ile kırmızı kanal ağırlıklı en yüksek nötr koyuluk oranını (0.0 - 1.0) hesaplar.
        /// Eşit olmayan ışık, gölge, pembe form baskısı ve hafif kağıt kavisine karşı dayanıklıdır.
        /// </summary>
        private static double CalculateBubbleFillRatio(SKColor[] pixels, int width, int height, int centerX, int centerY, int coreRadius)
        {
            int ringInner = coreRadius + 4;
            int ringOuter = coreRadius + 8;
            int ringInnerSq = ringInner * ringInner;
            int ringOuterSq = ringOuter * ringOuter;

            List<double> ringLuminances = new List<double>();
            for (int dy = -ringOuter; dy <= ringOuter; dy++)
            {
                int ny = centerY + dy;
                if (ny < 0 || ny >= height)
                    continue;

                int dy2 = dy * dy;
                int rowOffset = ny * width;

                for (int dx = -ringOuter; dx <= ringOuter; dx++)
                {
                    int nx = centerX + dx;
                    if (nx < 0 || nx >= width)
                        continue;

                    int d2 = (dx * dx) + dy2;
                    if (d2 >= ringInnerSq && d2 <= ringOuterSq)
                    {
                        ringLuminances.Add(GetRedWeightedLuminance(pixels[rowOffset + nx]));
                    }
                }
            }

            if (ringLuminances.Count == 0)
                return 0.0;

            ringLuminances.Sort();
            // Komşu karalı şıklardan etkilenmemek için halkanın %78. yüzdelik değeri yerel zemin alınır.
            double localPaperBg = ringLuminances[(int)(ringLuminances.Count * 0.78)];
            double threshold = localPaperBg * 0.68;

            int coreRadiusSq = coreRadius * coreRadius;
            double bestRatio = 0.0;

            foreach (var (ox, oy) in MicroAlignmentOffsets)
            {
                int scx = centerX + ox;
                int scy = centerY + oy;
                int totalPixels = 0;
                int darkPixels = 0;

                for (int dy = -coreRadius; dy <= coreRadius; dy++)
                {
                    int ny = scy + dy;
                    if (ny < 0 || ny >= height)
                        continue;

                    int dy2 = dy * dy;
                    int rowOffset = ny * width;

                    for (int dx = -coreRadius; dx <= coreRadius; dx++)
                    {
                        int nx = scx + dx;
                        if (nx < 0 || nx >= width)
                            continue;

                        if ((dx * dx) + dy2 <= coreRadiusSq)
                        {
                            totalPixels++;
                            SKColor c = pixels[rowOffset + nx];

                            // Pembe/kırmızı baskı çizgilerini elemek için nötr koyuluk + yerel zemin karşılaştırması.
                            if (GetRedWeightedLuminance(c) < threshold && Math.Abs(c.Red - c.Green) < 45)
                                darkPixels++;
                        }
                    }
                }

                if (totalPixels > 0)
                {
                    double ratio = (double)darkPixels / totalPixels;
                    if (ratio > bestRatio)
                        bestRatio = ratio;
                }
            }

            return bestRatio;
        }

        private static double GetRedWeightedLuminance(SKColor c) =>
            (c.Red * 700 + c.Green * 200 + c.Blue * 100) / 1000.0;

        private static double GetGrayLuminance(SKColor c) =>
            (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000.0;

        /// <summary>
        /// Kağıdı karmaşık arka plandan izole eder, 4 dış siyah çerçeve kenarını yerel kontrast ile örnekler,
        /// RANSAC doğru uydurma ve kesişim hesabıyla 4 köşe koordinatını (TL, TR, BL, BR) döndürür.
        /// </summary>
        private static SKPoint[] FindFormCorners(SKBitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            SKColor[] pixels = bmp.Pixels;

            SKPoint[] fallback =
            {
                new SKPoint(w * 0.05f, h * 0.05f),
                new SKPoint(w * 0.95f, h * 0.05f),
                new SKPoint(w * 0.05f, h * 0.95f),
                new SKPoint(w * 0.95f, h * 0.95f)
            };

            // 1. Küçültülmüş ızgarada adaptif kağıt maskesi ve morfolojik kapama
            int scale = Math.Max(1, w / 200);
            int sw = Math.Max(1, w / scale);
            int sh = Math.Max(1, h / scale);

            List<byte> centerReds = new List<byte>();
            for (int sy = (int)(sh * 0.30); sy < (int)(sh * 0.75); sy++)
            {
                int rowOffset = (sy * scale) * w;
                for (int sx = (int)(sw * 0.25); sx < (int)(sw * 0.75); sx++)
                {
                    SKColor c = pixels[rowOffset + (sx * scale)];
                    if (c.Red >= c.Blue - 10)
                        centerReds.Add(c.Red);
                }
            }

            if (centerReds.Count == 0)
                return fallback;

            centerReds.Sort();
            byte paperRedMed = centerReds[centerReds.Count / 2];
            int paperRedThr = Math.Max(105, (int)(paperRedMed * 0.72));

            bool[] paperMask = new bool[sw * sh];
            for (int sy = 0; sy < sh; sy++)
            {
                int srcRowOffset = (sy * scale) * w;
                int maskRowOffset = sy * sw;
                for (int sx = 0; sx < sw; sx++)
                {
                    SKColor c = pixels[srcRowOffset + (sx * scale)];
                    if (c.Red >= paperRedThr && c.Red >= c.Blue - 15 && c.Green >= paperRedThr * 0.55)
                        paperMask[maskRowOffset + sx] = true;
                }
            }

            bool[] closedMask = MorphErode(MorphDilate(paperMask, sw, sh, 3), sw, sh, 3);

            // 2. Görüntü merkezinden flood-fill ile yalnızca kağıt bileşenini ayır
            bool[]? sheetMask = ExtractCenterComponent(closedMask, sw, sh, out int pLeft, out int pRight, out int pTop, out int pBottom);
            if (sheetMask == null)
                return fallback;

            pLeft *= scale;
            pRight = Math.Min(w - 1, pRight * scale);
            pTop *= scale;
            pBottom = Math.Min(h - 1, pBottom * scale);

            int paperW = pRight - pLeft;
            int paperH = pBottom - pTop;
            if (paperW < w * 0.25 || paperH < h * 0.25)
                return fallback;

            // 3. Kağıt sınırlarından içeri tarayarak 4 dış siyah çerçeve kenarını örnekle
            List<(double x, double y)> topPoints = SampleTopEdge(pixels, w, h, sheetMask, sw, sh, scale, pLeft, pRight, paperH);
            List<(double x, double y)> bottomPoints = SampleBottomEdge(pixels, w, h, sheetMask, sw, sh, scale, pLeft, pRight, paperH);
            List<(double y, double x)> rightPoints = SampleRightEdge(pixels, w, h, sheetMask, sw, sh, scale, pTop, pBottom, paperW);
            List<(double y, double x)> leftPoints = SampleLeftEdge(pixels, w, h, sheetMask, sw, sh, scale, pTop, pBottom, paperW);

            // 4. RANSAC + En Küçük Kareler ile 4 kenar doğrusunu uydur
            double tol = Math.Max(4.0, w * 0.004);
            Line2D? topLine = FitLineRansac(topPoints, tol);
            Line2D? bottomLine = FitLineRansac(bottomPoints, tol);
            Line2D? leftLine = FitLineRansac(leftPoints, tol);
            Line2D? rightLine = FitLineRansac(rightPoints, tol);

            if (topLine == null || bottomLine == null || leftLine == null || rightLine == null)
                return fallback;

            SKPoint tl = IntersectHV(topLine.Value, leftLine.Value);
            SKPoint tr = IntersectHV(topLine.Value, rightLine.Value);
            SKPoint bl = IntersectHV(bottomLine.Value, leftLine.Value);
            SKPoint br = IntersectHV(bottomLine.Value, rightLine.Value);

            // 5. Köşe sırası ve minimum alan doğrulaması
            if (!IsValidQuad(tl, tr, bl, br, w, h))
                return fallback;

            return new[] { tl, tr, bl, br };
        }

        private readonly struct Line2D
        {
            public readonly double Slope;
            public readonly double Intercept;

            public Line2D(double slope, double intercept)
            {
                Slope = slope;
                Intercept = intercept;
            }
        }

        private static bool[] MorphDilate(bool[] src, int sw, int sh, int radius)
        {
            bool[] dst = new bool[sw * sh];
            for (int y = 0; y < sh; y++)
            {
                int y0 = Math.Max(0, y - radius);
                int y1 = Math.Min(sh - 1, y + radius);
                for (int x = 0; x < sw; x++)
                {
                    int x0 = Math.Max(0, x - radius);
                    int x1 = Math.Min(sw - 1, x + radius);
                    bool found = false;
                    for (int ny = y0; ny <= y1 && !found; ny++)
                    {
                        int row = ny * sw;
                        for (int nx = x0; nx <= x1; nx++)
                        {
                            if (src[row + nx])
                            {
                                found = true;
                                break;
                            }
                        }
                    }
                    dst[(y * sw) + x] = found;
                }
            }
            return dst;
        }

        private static bool[] MorphErode(bool[] src, int sw, int sh, int radius)
        {
            bool[] dst = new bool[sw * sh];
            for (int y = 0; y < sh; y++)
            {
                int y0 = Math.Max(0, y - radius);
                int y1 = Math.Min(sh - 1, y + radius);
                for (int x = 0; x < sw; x++)
                {
                    int x0 = Math.Max(0, x - radius);
                    int x1 = Math.Min(sw - 1, x + radius);
                    bool allTrue = true;
                    for (int ny = y0; ny <= y1 && allTrue; ny++)
                    {
                        int row = ny * sw;
                        for (int nx = x0; nx <= x1; nx++)
                        {
                            if (!src[row + nx])
                            {
                                allTrue = false;
                                break;
                            }
                        }
                    }
                    dst[(y * sw) + x] = allTrue;
                }
            }
            return dst;
        }

        private static bool[]? ExtractCenterComponent(
            bool[] mask, int sw, int sh,
            out int minX, out int maxX, out int minY, out int maxY)
        {
            minX = maxX = minY = maxY = 0;
            int seedX = sw / 2;
            int seedY = sh / 2;

            if (!mask[(seedY * sw) + seedX])
            {
                bool found = false;
                for (int dy = -20; dy <= 20 && !found; dy++)
                {
                    int ny = seedY + dy;
                    if (ny < 0 || ny >= sh)
                        continue;
                    for (int dx = -20; dx <= 20; dx++)
                    {
                        int nx = seedX + dx;
                        if (nx >= 0 && nx < sw && mask[(ny * sw) + nx])
                        {
                            seedX = nx;
                            seedY = ny;
                            found = true;
                            break;
                        }
                    }
                }
                if (!found)
                    return null;
            }

            bool[] visited = new bool[sw * sh];
            Queue<(int x, int y)> queue = new Queue<(int x, int y)>();
            visited[(seedY * sw) + seedX] = true;
            queue.Enqueue((seedX, seedY));

            minX = maxX = seedX;
            minY = maxY = seedY;

            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                if (cx < minX) minX = cx;
                if (cx > maxX) maxX = cx;
                if (cy < minY) minY = cy;
                if (cy > maxY) maxY = cy;

                TryEnqueue(cx + 1, cy);
                TryEnqueue(cx - 1, cy);
                TryEnqueue(cx, cy + 1);
                TryEnqueue(cx, cy - 1);
            }

            return visited;

            void TryEnqueue(int nx, int ny)
            {
                if (nx < 0 || nx >= sw || ny < 0 || ny >= sh)
                    return;
                int idx = (ny * sw) + nx;
                if (!visited[idx] && mask[idx])
                {
                    visited[idx] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        private static int FindPaperEdgeY(bool[] sheetMask, int sw, int sh, int scale, int x, bool fromTop)
        {
            int sx = Math.Clamp(x / scale, 0, sw - 1);
            if (fromTop)
            {
                for (int sy = 0; sy < sh; sy++)
                    if (sheetMask[(sy * sw) + sx])
                        return sy * scale;
            }
            else
            {
                for (int sy = sh - 1; sy >= 0; sy--)
                    if (sheetMask[(sy * sw) + sx])
                        return sy * scale;
            }
            return -1;
        }

        private static int FindPaperEdgeX(bool[] sheetMask, int sw, int sh, int scale, int y, bool fromLeft)
        {
            int sy = Math.Clamp(y / scale, 0, sh - 1);
            int row = sy * sw;
            if (fromLeft)
            {
                for (int sx = 0; sx < sw; sx++)
                    if (sheetMask[row + sx])
                        return sx * scale;
            }
            else
            {
                for (int sx = sw - 1; sx >= 0; sx--)
                    if (sheetMask[row + sx])
                        return sx * scale;
            }
            return -1;
        }

        private static double SampleLocalPaperLum(SKColor[] pixels, int w, int h, int x, int y, int dxIn, int dyIn)
        {
            double maxLum = 0;
            for (int step = 10; step <= 20; step += 5)
            {
                int sx = Math.Clamp(x + (dxIn * step), 0, w - 1);
                int sy = Math.Clamp(y + (dyIn * step), 0, h - 1);
                double lum = GetGrayLuminance(pixels[(sy * w) + sx]);
                if (lum > maxLum)
                    maxLum = lum;
            }
            return maxLum;
        }

        private static bool IsNeutralDark(SKColor c, double lumThreshold) =>
            GetGrayLuminance(c) < lumThreshold &&
            Math.Abs(c.Red - c.Green) < 38 &&
            Math.Abs(c.Red - c.Blue) < 42;

        private static bool IsLocalFrameBlack(SKColor[] pixels, int w, int h, int x, int y, int dxIn, int dyIn, out double localThreshold)
        {
            SKColor c = pixels[(y * w) + x];
            if (Math.Abs(c.Red - c.Green) >= 38 || Math.Abs(c.Red - c.Blue) >= 42)
            {
                localThreshold = 0;
                return false;
            }

            double localPaper = SampleLocalPaperLum(pixels, w, h, x, y, dxIn, dyIn);
            localThreshold = Math.Clamp(localPaper * 0.65, 48.0, 130.0);
            double strictThreshold = Math.Clamp(localPaper * 0.62, 48.0, 130.0);
            return GetGrayLuminance(c) < strictThreshold;
        }

        private static List<(double x, double y)> SampleTopEdge(
            SKColor[] pixels, int w, int h, bool[] sheetMask, int sw, int sh, int scale,
            int pLeft, int pRight, int paperH)
        {
            List<(double x, double y)> pts = new List<(double x, double y)>();
            int maxScanDepth = (int)(paperH * 0.16);

            for (int k = 0; k < 32; k++)
            {
                int x = (int)(pLeft + ((pRight - pLeft) * (0.20 + (0.68 * k / 31.0))));
                int py0 = FindPaperEdgeY(sheetMask, sw, sh, scale, x, fromTop: true);
                if (py0 < 0)
                    continue;

                int scanStart = Math.Max(12, py0 + 10);
                int scanEnd = Math.Min(h - 1, py0 + maxScanDepth);

                for (int y = scanStart; y < scanEnd; y++)
                {
                    if (!IsLocalFrameBlack(pixels, w, h, x, y, 0, 1, out double thr))
                        continue;

                    int hits = 0;
                    for (int dx = -8; dx <= 8; dx++)
                    {
                        int tx = x + dx;
                        if (tx < 0 || tx >= w)
                            continue;

                        if (IsNeutralDark(pixels[(y * w) + tx], thr) ||
                            (y + 1 < h && IsNeutralDark(pixels[((y + 1) * w) + tx], thr)) ||
                            (y - 1 >= 0 && IsNeutralDark(pixels[((y - 1) * w) + tx], thr)))
                        {
                            hits++;
                        }
                    }

                    if (hits < 12)
                        continue;

                    int aboveRed = 0;
                    for (int ky = 6; ky < 15; ky++)
                    {
                        if (y - ky >= 0 && pixels[((y - ky) * w) + x].Red > 110)
                            aboveRed++;
                    }

                    if (aboveRed >= 5)
                    {
                        pts.Add((x, y));
                        break;
                    }
                }
            }

            return pts;
        }

        private static List<(double x, double y)> SampleBottomEdge(
            SKColor[] pixels, int w, int h, bool[] sheetMask, int sw, int sh, int scale,
            int pLeft, int pRight, int paperH)
        {
            List<(double x, double y)> pts = new List<(double x, double y)>();
            int maxScanDepth = (int)(paperH * 0.16);

            for (int k = 0; k < 32; k++)
            {
                int x = (int)(pLeft + ((pRight - pLeft) * (0.14 + (0.76 * k / 31.0))));
                int py0 = FindPaperEdgeY(sheetMask, sw, sh, scale, x, fromTop: false);
                if (py0 < 0)
                    continue;

                int scanStart = Math.Min(h - 12, py0 - 6);
                int scanEnd = Math.Max(0, py0 - maxScanDepth);

                for (int y = scanStart; y > scanEnd; y--)
                {
                    if (!IsLocalFrameBlack(pixels, w, h, x, y, 0, -1, out double thr))
                        continue;

                    int hits = 0;
                    for (int dx = -8; dx <= 8; dx++)
                    {
                        int tx = x + dx;
                        if (tx < 0 || tx >= w)
                            continue;

                        if (IsNeutralDark(pixels[(y * w) + tx], thr) ||
                            (y + 1 < h && IsNeutralDark(pixels[((y + 1) * w) + tx], thr)) ||
                            (y - 1 >= 0 && IsNeutralDark(pixels[((y - 1) * w) + tx], thr)))
                        {
                            hits++;
                        }
                    }

                    if (hits < 12)
                        continue;

                    int inwardRed = 0;
                    int belowRed = 0;
                    for (int ky = 6; ky < 15; ky++)
                    {
                        if (y - ky >= 0 && pixels[((y - ky) * w) + x].Red > 110)
                            inwardRed++;
                    }
                    for (int ky = 5; ky < 14; ky++)
                    {
                        if (y + ky < h && pixels[((y + ky) * w) + x].Red > 110)
                            belowRed++;
                    }

                    if (inwardRed >= 5 && belowRed >= 4)
                    {
                        pts.Add((x, y));
                        break;
                    }
                }
            }

            return pts;
        }

        private static List<(double y, double x)> SampleRightEdge(
            SKColor[] pixels, int w, int h, bool[] sheetMask, int sw, int sh, int scale,
            int pTop, int pBottom, int paperW)
        {
            List<(double y, double x)> pts = new List<(double y, double x)>();
            int maxScanDepth = (int)(paperW * 0.14);

            for (int k = 0; k < 32; k++)
            {
                int y = (int)(pTop + ((pBottom - pTop) * (0.22 + (0.68 * k / 31.0))));
                int px0 = FindPaperEdgeX(sheetMask, sw, sh, scale, y, fromLeft: false);
                if (px0 < 0)
                    continue;

                int scanStart = Math.Min(w - 6, px0 + 10);
                int scanEnd = Math.Max(0, px0 - maxScanDepth);

                for (int x = scanStart; x > scanEnd; x--)
                {
                    if (!IsLocalFrameBlack(pixels, w, h, x, y, -1, 0, out double thr))
                        continue;

                    double localPaper = SampleLocalPaperLum(pixels, w, h, x, y, -1, 0);
                    int leftBright = 0;
                    int rowOffset = y * w;
                    for (int kx = 5; kx < 14; kx++)
                    {
                        if (x - kx >= 0 && pixels[rowOffset + (x - kx)].Red > localPaper * 0.72)
                            leftBright++;
                    }
                    if (leftBright < 5)
                        continue;

                    int hits = 0;
                    for (int dy = -18; dy <= 18; dy += 2)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= h)
                            continue;
                        int nRow = ny * w;
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int tx = x + dx;
                            if (tx >= 0 && tx < w && IsNeutralDark(pixels[nRow + tx], thr))
                            {
                                hits++;
                                break;
                            }
                        }
                    }

                    if (hits >= 15)
                    {
                        pts.Add((y, x));
                        break;
                    }
                }
            }

            return pts;
        }

        private static List<(double y, double x)> SampleLeftEdge(
            SKColor[] pixels, int w, int h, bool[] sheetMask, int sw, int sh, int scale,
            int pTop, int pBottom, int paperW)
        {
            List<(double y, double x)> pts = new List<(double y, double x)>();
            int maxScanDepth = (int)(paperW * 0.24);

            for (int k = 0; k < 32; k++)
            {
                int y = (int)(pTop + ((pBottom - pTop) * (0.22 + (0.68 * k / 31.0))));
                int px0 = FindPaperEdgeX(sheetMask, sw, sh, scale, y, fromLeft: true);
                if (px0 < 0)
                    continue;

                int scanStart = Math.Max(4, px0);
                int scanEnd = Math.Min(w - 1, px0 + maxScanDepth);

                for (int x = scanStart; x < scanEnd; x++)
                {
                    if (!IsLocalFrameBlack(pixels, w, h, x, y, 1, 0, out double thr))
                        continue;

                    // Kesikli zamanlama şeritlerini elemek için uzun dikey süreklilik (±22px) zorunludur.
                    int hits = 0;
                    for (int dy = -22; dy <= 22; dy += 2)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= h)
                            continue;
                        int nRow = ny * w;
                        for (int dx = -4; dx <= 4; dx++)
                        {
                            int tx = x + dx;
                            if (tx >= 0 && tx < w && IsNeutralDark(pixels[nRow + tx], thr))
                            {
                                hits++;
                                break;
                            }
                        }
                    }

                    if (hits < 19)
                        continue;

                    double localPaper = SampleLocalPaperLum(pixels, w, h, x, y, 1, 0);
                    int rightBright = 0;
                    int rowOffset = y * w;
                    for (int kx = 4; kx < 12; kx++)
                    {
                        if (x + kx < w && pixels[rowOffset + (x + kx)].Red > localPaper * 0.72)
                            rightBright++;
                    }

                    if (rightBright >= 4)
                    {
                        pts.Add((y, x));
                        break;
                    }
                }
            }

            return pts;
        }

        private static Line2D? FitLineRansac(List<(double a, double b)> pts, double tol)
        {
            int n = pts.Count;
            if (n < 2)
                return null;

            List<(double a, double b)> bestInliers = new List<(double a, double b)>();

            for (int i = 0; i < n; i++)
            {
                var (a1, b1) = pts[i];
                for (int j = i + 1; j < n; j++)
                {
                    var (a2, b2) = pts[j];
                    double da = a2 - a1;
                    if (Math.Abs(da) < 1e-6)
                        continue;

                    double slope = (b2 - b1) / da;
                    // Çerçeve kenarları yatay/dikey eksenden ~20°'den fazla sapmaz.
                    if (Math.Abs(slope) > 0.35)
                        continue;

                    double intercept = b1 - (slope * a1);
                    List<(double a, double b)> inliers = new List<(double a, double b)>();

                    for (int t = 0; t < n; t++)
                    {
                        var p = pts[t];
                        if (Math.Abs(p.b - ((slope * p.a) + intercept)) <= tol)
                            inliers.Add(p);
                    }

                    if (inliers.Count > bestInliers.Count)
                        bestInliers = inliers;
                }
            }

            if (bestInliers.Count < 2)
                return null;

            // En iyi inlier kümesi üzerinde en küçük kareler (Least Squares) iyileştirmesi
            double meanA = 0, meanB = 0;
            for (int i = 0; i < bestInliers.Count; i++)
            {
                meanA += bestInliers[i].a;
                meanB += bestInliers[i].b;
            }
            meanA /= bestInliers.Count;
            meanB /= bestInliers.Count;

            double num = 0, den = 0;
            for (int i = 0; i < bestInliers.Count; i++)
            {
                double da = bestInliers[i].a - meanA;
                num += da * (bestInliers[i].b - meanB);
                den += da * da;
            }

            double finalSlope = den > 1e-9 ? num / den : 0.0;
            double finalIntercept = meanB - (finalSlope * meanA);
            return new Line2D(finalSlope, finalIntercept);
        }

        private static SKPoint IntersectHV(Line2D hLine, Line2D vLine)
        {
            // y = mh*x + ch  ve  x = mv*y + cv
            double denom = 1.0 - (vLine.Slope * hLine.Slope);
            if (Math.Abs(denom) < 1e-9)
                return new SKPoint(0, 0);

            double x = ((vLine.Slope * hLine.Intercept) + vLine.Intercept) / denom;
            double y = (hLine.Slope * x) + hLine.Intercept;
            return new SKPoint((float)x, (float)y);
        }

        private static bool IsValidQuad(SKPoint tl, SKPoint tr, SKPoint bl, SKPoint br, int w, int h)
        {
            if (!(tl.X < tr.X && bl.X < br.X && tl.Y < bl.Y && tr.Y < br.Y))
                return false;

            // Shoelace formülü ile dörtgen alanı kontrolü (görüntünün en az %25'ini kaplamalı)
            double area = 0.5 * Math.Abs(
                (tl.X * tr.Y - tr.X * tl.Y) +
                (tr.X * br.Y - br.X * tr.Y) +
                (br.X * bl.Y - bl.X * br.Y) +
                (bl.X * tl.Y - tl.X * bl.Y));

            return area >= (w * h * 0.25);
        }

        /// <summary>
        /// 4 köşe koordinatını kullanarak gerçek 3x3 Homografi (projektif dönüşüm) matrisi çözer
        /// ve Bilinear interpolasyon ile görüntüyü 1200x1600 düzlemine aktarır.
        /// </summary>
        private static SKBitmap WarpPerspective(SKBitmap src, SKPoint[] corners, int targetW = TargetWidth, int targetH = TargetHeight)
        {
            int srcW = src.Width;
            int srcH = src.Height;
            SKColor[] srcPixels = src.Pixels;
            SKColor[] dstPixels = new SKColor[targetW * targetH];

            SKPoint[] dstQuad =
            {
                new SKPoint(0, 0),
                new SKPoint(targetW - 1, 0),
                new SKPoint(0, targetH - 1),
                new SKPoint(targetW - 1, targetH - 1)
            };

            double[] h = SolveHomography(dstQuad, corners);
            double h0 = h[0], h1 = h[1], h2 = h[2];
            double h3 = h[3], h4 = h[4], h5 = h[5];
            double h6 = h[6], h7 = h[7], h8 = h[8];

            for (int y = 0; y < targetH; y++)
            {
                double y1 = (h1 * y) + h2;
                double y4 = (h4 * y) + h5;
                double y7 = (h7 * y) + h8;
                int dstRowOffset = y * targetW;

                for (int x = 0; x < targetW; x++)
                {
                    double denom = (h6 * x) + y7;
                    double sx = ((h0 * x) + y1) / denom;
                    double sy = ((h3 * x) + y4) / denom;

                    int ix = (int)Math.Floor(sx);
                    int iy = (int)Math.Floor(sy);

                    if (ix >= 0 && ix < srcW - 1 && iy >= 0 && iy < srcH - 1)
                    {
                        double fx = sx - ix;
                        double fy = sy - iy;
                        double oneMinusFx = 1.0 - fx;
                        double oneMinusFy = 1.0 - fy;

                        int row0 = iy * srcW;
                        int row1 = row0 + srcW;

                        SKColor c00 = srcPixels[row0 + ix];
                        SKColor c10 = srcPixels[row0 + ix + 1];
                        SKColor c01 = srcPixels[row1 + ix];
                        SKColor c11 = srcPixels[row1 + ix + 1];

                        double w00 = oneMinusFx * oneMinusFy;
                        double w10 = fx * oneMinusFy;
                        double w01 = oneMinusFx * fy;
                        double w11 = fx * fy;

                        byte r = (byte)Math.Clamp((c00.Red * w00) + (c10.Red * w10) + (c01.Red * w01) + (c11.Red * w11), 0, 255);
                        byte g = (byte)Math.Clamp((c00.Green * w00) + (c10.Green * w10) + (c01.Green * w01) + (c11.Green * w11), 0, 255);
                        byte b = (byte)Math.Clamp((c00.Blue * w00) + (c10.Blue * w10) + (c01.Blue * w01) + (c11.Blue * w11), 0, 255);

                        dstPixels[dstRowOffset + x] = new SKColor(r, g, b);
                    }
                    else
                    {
                        int cx = Math.Clamp(ix, 0, srcW - 1);
                        int cy = Math.Clamp(iy, 0, srcH - 1);
                        dstPixels[dstRowOffset + x] = srcPixels[(cy * srcW) + cx];
                    }
                }
            }

            SKBitmap targetImage = new SKBitmap(targetW, targetH);
            targetImage.Pixels = dstPixels;
            return targetImage;
        }

        /// <summary>
        /// Kısmi pivotlamalı Gauss eliminasyonu ile 4 nokta çiftinden 3x3 Homografi matrisini (dst -> src) çözer.
        /// </summary>
        private static double[] SolveHomography(SKPoint[] dstPts, SKPoint[] srcPts)
        {
            const int n = 8;
            double[,] m = new double[n, n + 1];

            for (int i = 0; i < 4; i++)
            {
                double x = dstPts[i].X;
                double y = dstPts[i].Y;
                double u = srcPts[i].X;
                double v = srcPts[i].Y;

                int r1 = i * 2;
                int r2 = r1 + 1;

                m[r1, 0] = x; m[r1, 1] = y; m[r1, 2] = 1;
                m[r1, 6] = -u * x; m[r1, 7] = -u * y; m[r1, 8] = u;

                m[r2, 3] = x; m[r2, 4] = y; m[r2, 5] = 1;
                m[r2, 6] = -v * x; m[r2, 7] = -v * y; m[r2, 8] = v;
            }

            for (int col = 0; col < n; col++)
            {
                int pivotRow = col;
                double maxAbs = Math.Abs(m[col, col]);
                for (int r = col + 1; r < n; r++)
                {
                    double val = Math.Abs(m[r, col]);
                    if (val > maxAbs)
                    {
                        maxAbs = val;
                        pivotRow = r;
                    }
                }

                if (pivotRow != col)
                {
                    for (int c = col; c <= n; c++)
                    {
                        (m[col, c], m[pivotRow, c]) = (m[pivotRow, c], m[col, c]);
                    }
                }

                double pivot = m[col, col];
                if (Math.Abs(pivot) < 1e-12)
                    continue;

                for (int c = col; c <= n; c++)
                    m[col, c] /= pivot;

                for (int r = 0; r < n; r++)
                {
                    if (r == col)
                        continue;

                    double factor = m[r, col];
                    for (int c = col; c <= n; c++)
                        m[r, c] -= factor * m[col, c];
                }
            }

            return new[]
            {
                m[0, n], m[1, n], m[2, n],
                m[3, n], m[4, n], m[5, n],
                m[6, n], m[7, n], 1.0
            };
        }
    }
}
