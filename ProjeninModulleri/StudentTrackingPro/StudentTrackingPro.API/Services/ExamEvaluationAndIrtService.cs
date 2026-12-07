using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Services
{
    public sealed class ExamEvaluationAndIrtService : IExamEvaluationAndIrtService
    {
        private enum AnswerOutcome
        {
            Blank = 0,
            Correct = 1,
            Wrong = 2
        }

        private readonly AppDbContext _context;

        public ExamEvaluationAndIrtService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<ExamEvaluationResponseDto?> EvaluateExamAsync(int examId, CancellationToken ct = default)
        {
            var exam = await _context.Exams
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == examId, ct);

            if (exam == null)
            {
                return null;
            }

            var achievements = await _context.Achievements
                .AsNoTracking()
                .Where(a => a.ExamId == examId)
                .OrderBy(a => a.QuestionNoA)
                .ThenBy(a => a.Id)
                .ToListAsync(ct);

            var omrForms = await _context.OMRForms
                .AsNoTracking()
                .Where(f => f.ExamId == examId)
                .Include(f => f.Student)
                    .ThenInclude(s => s!.Institution)
                .Include(f => f.Analysis)
                .ToListAsync(ct);

            bool hasAnyAnalysis = omrForms.Any(f => f.Analysis != null);
            bool hasCalibratedItems = achievements.Any(a =>
                Math.Abs(SanitizeDouble(a.Difficulty, 0.0)) > 1e-6 ||
                Math.Abs(SanitizeDouble(a.Discrimination, 1.0) - 1.0) > 1e-6);

            bool isCalibrated = omrForms.Count > 0 && (hasAnyAnalysis || hasCalibratedItems);

            string statusMessage;
            if (achievements.Count == 0)
            {
                statusMessage = "Bu sınava tanımlı soru veya kazanım kaydı bulunamadı.";
            }
            else if (omrForms.Count == 0)
            {
                statusMessage = "Bu sınava ait henüz okunmuş optik form bulunmuyor.";
            }
            else if (isCalibrated)
            {
                statusMessage = $"A/B kitapçık değerlendirmesi ve kayıtlı 2PL IRT parametreleri yüklendi ({omrForms.Count} öğrenci).";
            }
            else
            {
                statusMessage = $"A/B kitapçık D/Y/B değerlendirmesi tamamlandı ({omrForms.Count} öğrenci). 2PL IRT kalibrasyonu çalıştırılmaya hazır.";
            }

            var thetas = new double[omrForms.Count];
            for (int i = 0; i < omrForms.Count; i++)
            {
                double storedTheta = omrForms[i].Analysis?.ThetaScore ?? 0.0;
                thetas[i] = Math.Round(Math.Clamp(SanitizeDouble(storedTheta, 0.0), -3.5, 3.5), 3);
            }

            var itemDifficulties = achievements
                .Select(a => Math.Round(Math.Clamp(SanitizeDouble(a.Difficulty, 0.0), -3.0, 3.0), 3))
                .ToArray();

            var itemDiscriminations = achievements
                .Select(a => Math.Round(Math.Clamp(SanitizeDouble(a.Discrimination, 1.0), 0.35, 2.50), 3))
                .ToArray();

            var evaluation = EvaluateResponses(exam, achievements, omrForms, itemDifficulties, itemDiscriminations, thetas, isCalibrated, statusMessage);
            return evaluation.Response;
        }

        public async Task<ExamEvaluationResponseDto?> CalibrateExamIrtAsync(int examId, CancellationToken ct = default)
        {
            var exam = await _context.Exams
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == examId, ct);

            if (exam == null)
            {
                return null;
            }

            var achievements = await _context.Achievements
                .Where(a => a.ExamId == examId)
                .OrderBy(a => a.QuestionNoA)
                .ThenBy(a => a.Id)
                .ToListAsync(ct);

            var omrForms = await _context.OMRForms
                .Where(f => f.ExamId == examId)
                .Include(f => f.Student)
                    .ThenInclude(s => s!.Institution)
                .Include(f => f.Analysis)
                .ToListAsync(ct);

            int participantCount = omrForms.Count;
            int itemCount = achievements.Count;

            // Katılımcı veya soru yoksa veritabanını bozmadan uyarı mesajıyla mevcut durumu döndür.
            if (participantCount == 0 || itemCount == 0)
            {
                var currentDifficulties = achievements
                    .Select(a => Math.Round(Math.Clamp(SanitizeDouble(a.Difficulty, 0.0), -3.0, 3.0), 3))
                    .ToArray();

                var currentDiscriminations = achievements
                    .Select(a => Math.Round(Math.Clamp(SanitizeDouble(a.Discrimination, 1.0), 0.35, 2.50), 3))
                    .ToArray();

                var emptyThetas = omrForms
                    .Select(f => Math.Round(Math.Clamp(SanitizeDouble(f.Analysis?.ThetaScore ?? 0.0, 0.0), -3.5, 3.5), 3))
                    .ToArray();

                string warningMessage = participantCount == 0
                    ? "Uyarı: Bu sınava ait okunmuş optik form (katılımcı) bulunmadığı için 2PL IRT kalibrasyonu çalıştırılmadı."
                    : "Uyarı: Bu sınava ait soru/kazanım anahtarı bulunmadığı için 2PL IRT kalibrasyonu çalıştırılmadı.";

                return EvaluateResponses(
                    exam,
                    achievements,
                    omrForms,
                    currentDifficulties,
                    currentDiscriminations,
                    emptyThetas,
                    isCalibrated: false,
                    statusMessage: warningMessage).Response;
            }

            // A/B kitapçık eşleştirmesine göre ikili IRT yanıt matrisini (Doğru = 1, Yanlış/Boş = 0) oluştur.
            int[,] binaryMatrix = BuildBinaryResponseMatrix(achievements, omrForms);

            // 2PL IRT MAP + Laplace/Bayes yumuşatmalı kalibrasyon
            var (calibratedB, calibratedA, calibratedTheta) = RunTwoParameterLogisticMapCalibration(binaryMatrix, participantCount, itemCount);

            // Achievement tablosundaki Difficulty (b) ve Discrimination (a) alanlarını güncelle.
            for (int j = 0; j < itemCount; j++)
            {
                achievements[j].Difficulty = calibratedB[j];
                achievements[j].Discrimination = calibratedA[j];
            }

            // Analyses tablosunda mevcut kayıtları koruyarak yalnızca ThetaScore alanını güncelle veya yeni kayıt ekle.
            var validFormIds = omrForms
                .Where(f => f.Id.HasValue)
                .Select(f => f.Id!.Value)
                .Distinct()
                .ToList();

            var existingAnalysesByFormId = validFormIds.Count > 0
                ? await _context.Analyses
                    .Where(an => validFormIds.Contains(an.OMRFormId))
                    .ToDictionaryAsync(an => an.OMRFormId, ct)
                : new Dictionary<int, Analysis>();

            for (int i = 0; i < participantCount; i++)
            {
                var form = omrForms[i];
                if (!form.Id.HasValue)
                {
                    continue;
                }

                int formId = form.Id.Value;
                double thetaValue = calibratedTheta[i];

                if (existingAnalysesByFormId.TryGetValue(formId, out var existingAnalysis))
                {
                    // Mevcut MasteryProbabilitiesJson, PromptString ve AiAnalysisReport alanlarına dokunulmaz!
                    existingAnalysis.ThetaScore = thetaValue;
                }
                else if (form.Analysis != null)
                {
                    form.Analysis.ThetaScore = thetaValue;
                    existingAnalysesByFormId[formId] = form.Analysis;
                }
                else
                {
                    var newAnalysis = new Analysis
                    {
                        OMRFormId = formId,
                        ThetaScore = thetaValue,
                        CreationDate = DateTime.Now
                    };
                    await _context.Analyses.AddAsync(newAnalysis, ct);
                    existingAnalysesByFormId[formId] = newAnalysis;
                }
            }

            await _context.SaveChangesAsync(ct);

            string calibratedMessage =
                $"2PL IRT kalibrasyonu başarıyla tamamlandı ve kaydedildi ({participantCount} öğrenci, {itemCount} soru).";

            return EvaluateResponses(
                exam,
                achievements,
                omrForms,
                calibratedB,
                calibratedA,
                calibratedTheta,
                isCalibrated: true,
                statusMessage: calibratedMessage).Response;
        }

        private static int[,] BuildBinaryResponseMatrix(IReadOnlyList<Achievement> achievements, IReadOnlyList<OMRForm> omrForms)
        {
            int n = omrForms.Count;
            int m = achievements.Count;
            var matrix = new int[n, m];

            for (int i = 0; i < n; i++)
            {
                var form = omrForms[i];
                bool isBookletB = IsBookletB(form.BookletType);
                string markedAnswer = form.MarkedAnswer ?? string.Empty;

                for (int j = 0; j < m; j++)
                {
                    var outcome = GradeSingleQuestion(achievements[j], isBookletB, markedAnswer);
                    matrix[i, j] = outcome == AnswerOutcome.Correct ? 1 : 0;
                }
            }

            return matrix;
        }

        private static (double[] DifficultyB, double[] DiscriminationA, double[] Theta) RunTwoParameterLogisticMapCalibration(
            int[,] matrix,
            int n,
            int m)
        {
            var b = new double[m];
            var a = new double[m];
            var aPrior = new double[m];
            var theta = new double[n];

            var studentScores = new double[n];
            var itemCorrectCounts = new int[m];

            for (int i = 0; i < n; i++)
            {
                int rowSum = 0;
                for (int j = 0; j < m; j++)
                {
                    int x = matrix[i, j];
                    rowSum += x;
                    itemCorrectCounts[j] += x;
                }
                studentScores[i] = rowSum;
            }

            double meanTotalScore = 0.0;
            for (int i = 0; i < n; i++)
            {
                meanTotalScore += studentScores[i];
            }
            meanTotalScore /= n;

            double sumSqTotalScore = 0.0;
            for (int i = 0; i < n; i++)
            {
                double diffS = studentScores[i] - meanTotalScore;
                sumSqTotalScore += diffS * diffS;
            }

            double shrinkageWeight = n / (n + 5.0);

            // 1) Madde başlangıç zorluk (b_j) ve nokta-çift serili korelasyon tabanlı ayırt edicilik (a_j) hesabı
            for (int j = 0; j < m; j++)
            {
                // Laplace / Bayes yumuşatmalı doğru oranı: p_j = (c_j + 0.5) / (N + 1.0)
                double pj = (itemCorrectCounts[j] + 0.5) / (n + 1.0);
                double rawB = -Math.Log(pj / (1.0 - pj));
                b[j] = Math.Clamp(SanitizeDouble(rawB, 0.0), -3.0, 3.0);

                // Nokta-çift serili korelasyon (r_pb)
                double meanItem = (double)itemCorrectCounts[j] / n;
                double covItemScore = 0.0;
                double sumSqItem = 0.0;

                for (int i = 0; i < n; i++)
                {
                    double diffX = matrix[i, j] - meanItem;
                    double diffS = studentScores[i] - meanTotalScore;
                    covItemScore += diffX * diffS;
                    sumSqItem += diffX * diffX;
                }

                double denom = Math.Sqrt(sumSqItem * sumSqTotalScore);
                double rpb = 0.0;
                if (n >= 2 && denom > 1e-9 && double.IsFinite(denom))
                {
                    rpb = Math.Clamp(SanitizeDouble(covItemScore / denom, 0.0), -0.99, 0.99);
                }

                double r2Clamped = Math.Min(0.85, rpb * rpb);
                double approxSlope = (1.7 * rpb) / Math.Sqrt(1.0 - r2Clamped);
                double shrunkA = 1.0 + shrinkageWeight * (approxSlope - 0.3);

                aPrior[j] = Math.Clamp(SanitizeDouble(shrunkA, 1.0), 0.35, 2.50);
                a[j] = aPrior[j];
            }

            // 2) Öğrenci başlangıç yetenek (theta_i) tahmini
            for (int i = 0; i < n; i++)
            {
                double pi = (studentScores[i] + 0.5) / (m + 1.0);
                double rawTheta = Math.Log(pi / (1.0 - pi));
                theta[i] = Math.Clamp(SanitizeDouble(rawTheta, 0.0), -3.5, 3.5);
            }

            // 3) 10 iterasyon alternatif 2PL MAP (Newton-Raphson, N(0,1) önsel düzenlileştirmeli)
            const int maxIterations = 10;
            const double bPriorVariance = 2.25; // 1.5^2
            const double aPriorVariance = 0.25; // 0.5^2

            for (int iter = 0; iter < maxIterations; iter++)
            {
                // Öğrenci yetenek güncellemesi: N(0, 1) önsel
                UpdateStudentThetasMap(matrix, n, m, a, b, theta);

                // N >= 3 olduğunda madde zorluklarını (b_j) N(0, 1.5^2) önseliyle MAP adımıyla rafine et
                if (n >= 3)
                {
                    for (int j = 0; j < m; j++)
                    {
                        double aj = a[j];
                        double bj = b[j];
                        double gradB = -bj / bPriorVariance;
                        double infoB = 1.0 / bPriorVariance;

                        for (int i = 0; i < n; i++)
                        {
                            double p = Compute2PlProbability(aj, theta[i], bj);
                            // d/db_j [ X_ij ln P + (1 - X_ij) ln(1 - P) ] = -a_j * (X_ij - P_ij) = a_j * (P_ij - X_ij)
                            gradB += aj * (p - matrix[i, j]);
                            infoB += aj * aj * p * (1.0 - p);
                        }

                        if (infoB > 1e-9 && double.IsFinite(gradB) && double.IsFinite(infoB))
                        {
                            double stepB = Math.Clamp(gradB / infoB, -1.0, 1.0);
                            b[j] = Math.Clamp(SanitizeDouble(bj + stepB, bj), -3.0, 3.0);
                        }
                    }
                }

                // N >= 5 olduğunda ayırt ediciliği (a_j) başlangıç önseli etrafında kararlı MAP adımıyla rafine et
                if (n >= 5)
                {
                    for (int j = 0; j < m; j++)
                    {
                        double aj = a[j];
                        double bj = b[j];
                        double gradA = -(aj - aPrior[j]) / aPriorVariance;
                        double infoA = 1.0 / aPriorVariance;

                        for (int i = 0; i < n; i++)
                        {
                            double diff = theta[i] - bj;
                            double p = Compute2PlProbability(aj, theta[i], bj);
                            gradA += diff * (matrix[i, j] - p);
                            infoA += diff * diff * p * (1.0 - p);
                        }

                        if (infoA > 1e-9 && double.IsFinite(gradA) && double.IsFinite(infoA))
                        {
                            double stepA = Math.Clamp(gradA / infoA, -0.4, 0.4);
                            a[j] = Math.Clamp(SanitizeDouble(aj + stepA, aPrior[j]), 0.35, 2.50);
                        }
                    }
                }
            }

            // Nihai madde parametreleriyle öğrenci yeteneklerini son kez dengele
            UpdateStudentThetasMap(matrix, n, m, a, b, theta);

            // Tüm çıktıları sınırla, NaN/Infinity kontrolünden geçir ve 3 ondalık basamağa yuvarla
            for (int j = 0; j < m; j++)
            {
                b[j] = Math.Round(Math.Clamp(SanitizeDouble(b[j], 0.0), -3.0, 3.0), 3);
                a[j] = Math.Round(Math.Clamp(SanitizeDouble(a[j], 1.0), 0.35, 2.50), 3);
            }

            for (int i = 0; i < n; i++)
            {
                theta[i] = Math.Round(Math.Clamp(SanitizeDouble(theta[i], 0.0), -3.5, 3.5), 3);
            }

            return (b, a, theta);
        }

        private static void UpdateStudentThetasMap(
            int[,] matrix,
            int n,
            int m,
            double[] a,
            double[] b,
            double[] theta)
        {
            for (int i = 0; i < n; i++)
            {
                double currentTheta = theta[i];
                double grad = -currentTheta; // N(0, 1) önsel 1. türev
                double info = 1.0;           // N(0, 1) önsel Fisher bilgisi

                for (int j = 0; j < m; j++)
                {
                    double aj = a[j];
                    double p = Compute2PlProbability(aj, currentTheta, b[j]);
                    grad += aj * (matrix[i, j] - p);
                    info += aj * aj * p * (1.0 - p);
                }

                if (info > 1e-9 && double.IsFinite(grad) && double.IsFinite(info))
                {
                    double step = Math.Clamp(grad / info, -1.5, 1.5);
                    theta[i] = Math.Clamp(SanitizeDouble(currentTheta + step, 0.0), -3.5, 3.5);
                }
            }
        }

        private static double Compute2PlProbability(double a, double theta, double b)
        {
            double exponent = Math.Clamp(-a * (theta - b), -30.0, 30.0);
            double p = 1.0 / (1.0 + Math.Exp(exponent));
            return Math.Clamp(SanitizeDouble(p, 0.5), 1e-6, 1.0 - 1e-6);
        }

        private static (ExamEvaluationResponseDto Response, int[,] Matrix) EvaluateResponses(
            Exam exam,
            IReadOnlyList<Achievement> achievements,
            IReadOnlyList<OMRForm> omrForms,
            IReadOnlyList<double> itemDifficulties,
            IReadOnlyList<double> itemDiscriminations,
            IReadOnlyList<double> studentThetas,
            bool isCalibrated,
            string statusMessage)
        {
            int n = omrForms.Count;
            int m = achievements.Count;
            var matrix = new int[n, m];

            var qCorrectCounts = new int[m];
            var qWrongCounts = new int[m];
            var qBlankCounts = new int[m];

            var studentDtos = new List<StudentExamEvaluationDto>(n);

            for (int i = 0; i < n; i++)
            {
                var form = omrForms[i];
                bool isBookletB = IsBookletB(form.BookletType);
                string normalizedBooklet = NormalizeBookletType(form.BookletType);
                string markedAnswer = form.MarkedAnswer ?? string.Empty;

                int sCorrect = 0;
                int sWrong = 0;
                int sBlank = 0;

                var achievementBuckets = new Dictionary<string, StudentAchievementSummaryDto>(StringComparer.OrdinalIgnoreCase);

                for (int j = 0; j < m; j++)
                {
                    var achievement = achievements[j];
                    var outcome = GradeSingleQuestion(achievement, isBookletB, markedAnswer);

                    string achievementLabel = string.IsNullOrWhiteSpace(achievement.AchievementString)
                        ? $"Soru {achievement.QuestionNoA}"
                        : achievement.AchievementString.Trim();

                    if (!achievementBuckets.TryGetValue(achievementLabel, out var bucket))
                    {
                        bucket = new StudentAchievementSummaryDto
                        {
                            AchievementName = achievementLabel
                        };
                        achievementBuckets[achievementLabel] = bucket;
                    }

                    switch (outcome)
                    {
                        case AnswerOutcome.Correct:
                            matrix[i, j] = 1;
                            sCorrect++;
                            qCorrectCounts[j]++;
                            bucket.CorrectCount++;
                            break;

                        case AnswerOutcome.Wrong:
                            matrix[i, j] = 0;
                            sWrong++;
                            qWrongCounts[j]++;
                            bucket.WrongCount++;
                            break;

                        default:
                            matrix[i, j] = 0;
                            sBlank++;
                            qBlankCounts[j]++;
                            bucket.BlankCount++;
                            break;
                    }
                }

                double netScore = Math.Round(sCorrect - (sWrong * 0.25), 2);
                double successRatePercent = m > 0
                    ? Math.Round((sCorrect * 100.0) / m, 1)
                    : 0.0;

                double thetaScore = i < studentThetas.Count
                    ? Math.Round(Math.Clamp(SanitizeDouble(studentThetas[i], 0.0), -3.5, 3.5), 3)
                    : 0.0;

                var weakAchievements = achievementBuckets.Values
                    .Where(b => b.WrongCount > 0 || b.BlankCount > 0)
                    .OrderByDescending(b => b.WrongCount + b.BlankCount)
                    .ThenByDescending(b => b.WrongCount)
                    .ThenBy(b => b.AchievementName)
                    .ToList();

                studentDtos.Add(new StudentExamEvaluationDto
                {
                    OmrFormId = form.Id ?? 0,
                    StudentId = form.StudentId ?? form.Student?.Id ?? 0,
                    StudentNo = form.Student?.StudentNo ?? string.Empty,
                    StudentName = form.Student?.NameSurname ?? string.Empty,
                    InstitutionName = form.Student?.Institution?.Name ?? string.Empty,
                    BookletType = normalizedBooklet,
                    CorrectCount = sCorrect,
                    WrongCount = sWrong,
                    BlankCount = sBlank,
                    NetScore = netScore,
                    SuccessRatePercent = successRatePercent,
                    ThetaScore = thetaScore,
                    AbilityLevel = GetAbilityLevel(thetaScore),
                    WeakAchievements = weakAchievements
                });
            }

            var questionDtos = new List<QuestionCalibrationItemDto>(m);
            for (int j = 0; j < m; j++)
            {
                var achievement = achievements[j];
                double difficulty = j < itemDifficulties.Count
                    ? Math.Round(Math.Clamp(SanitizeDouble(itemDifficulties[j], 0.0), -3.0, 3.0), 3)
                    : 0.0;

                double discrimination = j < itemDiscriminations.Count
                    ? Math.Round(Math.Clamp(SanitizeDouble(itemDiscriminations[j], 1.0), 0.35, 2.50), 3)
                    : 1.0;

                double correctRatePercent = n > 0
                    ? Math.Round((qCorrectCounts[j] * 100.0) / n, 1)
                    : 0.0;

                questionDtos.Add(new QuestionCalibrationItemDto
                {
                    AchievementId = achievement.Id,
                    QuestionNoA = achievement.QuestionNoA,
                    QuestionNoB = achievement.QuestionNoB,
                    TrueAnswer = achievement.TrueAnswer?.Trim().ToUpperInvariant() ?? string.Empty,
                    AchievementString = achievement.AchievementString?.Trim() ?? string.Empty,
                    CorrectCount = qCorrectCounts[j],
                    WrongCount = qWrongCounts[j],
                    BlankCount = qBlankCounts[j],
                    CorrectRatePercent = correctRatePercent,
                    Difficulty = difficulty,
                    Discrimination = discrimination,
                    DifficultyLabel = GetDifficultyLabel(difficulty)
                });
            }

            var sortedStudents = studentDtos
                .OrderByDescending(s => s.NetScore)
                .ThenByDescending(s => s.ThetaScore)
                .ThenBy(s => s.StudentNo)
                .ToList();

            double averageNet = sortedStudents.Count > 0
                ? Math.Round(SanitizeDouble(sortedStudents.Average(s => s.NetScore), 0.0), 2)
                : 0.0;

            int questionCount = m > 0 ? m : (exam.NumberOfQuestion ?? 0);

            var response = new ExamEvaluationResponseDto
            {
                ExamId = exam.Id ?? 0,
                ExamName = exam.Name ?? string.Empty,
                QuestionCount = questionCount,
                ParticipantCount = n,
                IsCalibrated = isCalibrated,
                AverageNet = averageNet,
                StatusMessage = statusMessage,
                Students = sortedStudents,
                Questions = questionDtos
            };

            return (response, matrix);
        }

        private static AnswerOutcome GradeSingleQuestion(Achievement achievement, bool isBookletB, string markedAnswer)
        {
            int answerIndex = (isBookletB ? achievement.QuestionNoB : achievement.QuestionNoA) - 1;
            if (answerIndex < 0 || answerIndex >= markedAnswer.Length)
            {
                return AnswerOutcome.Blank;
            }

            char markedChar = markedAnswer[answerIndex];
            if (markedChar == '_' || markedChar == '?' || markedChar == '\0' || char.IsWhiteSpace(markedChar))
            {
                return AnswerOutcome.Blank;
            }

            string? trueAnswerRaw = achievement.TrueAnswer?.Trim();
            if (string.IsNullOrEmpty(trueAnswerRaw))
            {
                return AnswerOutcome.Blank;
            }

            char expectedChar = char.ToUpperInvariant(trueAnswerRaw[0]);
            char actualChar = char.ToUpperInvariant(markedChar);

            return actualChar == expectedChar
                ? AnswerOutcome.Correct
                : AnswerOutcome.Wrong;
        }

        private static bool IsBookletB(string? bookletType)
        {
            return string.Equals(bookletType?.Trim(), "B", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeBookletType(string? bookletType)
        {
            if (string.IsNullOrWhiteSpace(bookletType))
            {
                return "A";
            }

            return IsBookletB(bookletType) ? "B" : bookletType.Trim().ToUpperInvariant();
        }

        private static string GetDifficultyLabel(double b)
        {
            if (b <= -1.2)
            {
                return "Çok Kolay";
            }

            if (b <= -0.4)
            {
                return "Kolay";
            }

            if (b < 0.4)
            {
                return "Orta";
            }

            if (b < 1.2)
            {
                return "Zor";
            }

            return "Çok Zor";
        }

        private static string GetAbilityLevel(double theta)
        {
            if (theta >= 1.2)
            {
                return "İleri Düzey";
            }

            if (theta >= 0.3)
            {
                return "Orta-Üst";
            }

            if (theta >= -0.5)
            {
                return "Orta";
            }

            return "Destek Gerekli";
        }

        private static double SanitizeDouble(double value, double fallback)
        {
            return double.IsFinite(value) ? value : fallback;
        }
    }
}
