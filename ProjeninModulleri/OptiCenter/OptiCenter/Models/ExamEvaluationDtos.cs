using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace OptiCenter.Models
{
    public sealed class ExamSummaryItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int NumberOfQuestion { get; set; }
        public DateTime ExamDate { get; set; }

        [JsonIgnore]
        public string DisplayTitle => $"{Name} ({NumberOfQuestion} Soru - {ExamDate:dd.MM.yyyy})";
    }

    public sealed class ExamEvaluationResponseDto
    {
        public int ExamId { get; set; }
        public string ExamName { get; set; } = string.Empty;
        public int QuestionCount { get; set; }
        public int ParticipantCount { get; set; }
        public bool IsCalibrated { get; set; }
        public double AverageNet { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
        public List<StudentExamEvaluationDto> Students { get; set; } = new();
        public List<QuestionCalibrationItemDto> Questions { get; set; } = new();
    }

    public sealed class StudentExamEvaluationDto
    {
        public int OmrFormId { get; set; }
        public int StudentId { get; set; }
        public string StudentNo { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string InstitutionName { get; set; } = string.Empty;
        public string BookletType { get; set; } = "A";
        public int CorrectCount { get; set; }
        public int WrongCount { get; set; }
        public int BlankCount { get; set; }
        public double NetScore { get; set; }
        public double SuccessRatePercent { get; set; }
        public double ThetaScore { get; set; }
        public string AbilityLevel { get; set; } = string.Empty;
        public List<StudentAchievementSummaryDto> WeakAchievements { get; set; } = new();

        [JsonIgnore]
        public string WeakAchievementsText =>
            WeakAchievements is { Count: > 0 }
                ? string.Join(", ", WeakAchievements.Take(4).Select(w => $"{w.AchievementName} ({w.WrongCount}Y/{w.BlankCount}B)"))
                  + (WeakAchievements.Count > 4 ? $" +{WeakAchievements.Count - 4}" : "")
                : "Tüm kazanımlar tam";
    }

    public sealed class StudentAchievementSummaryDto
    {
        public string AchievementName { get; set; } = string.Empty;
        public int CorrectCount { get; set; }
        public int WrongCount { get; set; }
        public int BlankCount { get; set; }
    }

    public sealed class QuestionCalibrationItemDto
    {
        public int AchievementId { get; set; }
        public int QuestionNoA { get; set; }
        public int QuestionNoB { get; set; }
        public string TrueAnswer { get; set; } = string.Empty;
        public string AchievementString { get; set; } = string.Empty;
        public int CorrectCount { get; set; }
        public int WrongCount { get; set; }
        public int BlankCount { get; set; }
        public double CorrectRatePercent { get; set; }
        public double Difficulty { get; set; }
        public double Discrimination { get; set; }
        public string DifficultyLabel { get; set; } = string.Empty;
    }
}
