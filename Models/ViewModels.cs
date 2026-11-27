using System.ComponentModel.DataAnnotations;

namespace DrivingLessons.Models;

public class SettingsVm
{
    [Range(1, 100), Display(Name = "Questions per test")] public int QuestionsPerTest { get; set; } = 10;
    [Range(0, 120), Display(Name = "seconds per question (0 = no time limit)")] public int SecondsPerQuestion { get; set; } = 1;
    [Range(1, 100), Display(Name = "Pass mark (%)")] public int PassMarkPercent { get; set; } = 80;
    public int ActiveQuestions { get; set; }
}

public class LearnerSettingsVm
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";

    public bool UseDefaultQuestions { get; set; } = true;
    [Range(1, 100), Display(Name = "Questions per test")] public int QuestionsPerTest { get; set; } = 10;

    public bool UseDefaultTime { get; set; } = true;
    [Range(0, 120), Display(Name = "seconds per question (0 = no time limit)")] public int SecondsPerQuestion { get; set; } = 1;
    public bool ReduceTime { get; set; }
    [Display(Name = "Reduce by (seconds)")] public int? ReduceBySeconds { get; set; }
    [Display(Name = "Until it reaches (seconds per question)")] public int? TargetSeconds { get; set; }

    // shown for reference only
    public int DefaultQuestions { get; set; }
    public int DefaultSeconds { get; set; }
}

public class QuizVm
{
    public int AttemptId { get; set; }
    public List<Question> Questions { get; set; } = new();
    public int TimeLimitSeconds { get; set; }
    public int? SecondsLeft { get; set; }
}

public class RegisterVm
{
    [Required, StringLength(120), Display(Name = "Driving school name")] public string SchoolName { get; set; } = "";
    [Required, StringLength(100), Display(Name = "Your full name")] public string FullName { get; set; } = "";

    [Required, RegularExpression(@"^[a-zA-Z0-9._-]{3,30}$", ErrorMessage = "3 to 30 letters, numbers, dot, dash or underscore.")]
    public string Username { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match."), DataType(DataType.Password), Display(Name = "Repeat password")] public string ConfirmPassword { get; set; } = "";
}

public class NewLearnerVm
{
    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";

    [Required, RegularExpression(@"^[a-zA-Z0-9._-]{3,30}$", ErrorMessage = "3 to 30 letters, numbers, dot, dash or underscore.")]
    public string Username { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 6), Display(Name = "Temporary password")] public string Password { get; set; } = "";
}

public class QuestionVm
{
    public int? Id { get; set; }
    [Required, StringLength(60)] public string Category { get; set; } = "General";
    [Required, StringLength(500)] public string Text { get; set; } = "";
    [Required, StringLength(250), Display(Name = "Option A")] public string OptionA { get; set; } = "";
    [Required, StringLength(250), Display(Name = "Option B")] public string OptionB { get; set; } = "";
    [Required, StringLength(250), Display(Name = "Option C")] public string OptionC { get; set; } = "";
    [Required, StringLength(250), Display(Name = "Option D")] public string OptionD { get; set; } = "";
    [Required, RegularExpression("^[A-D]$"), Display(Name = "Correct answer")] public string CorrectOption { get; set; } = "A";
    [StringLength(500), Display(Name = "Explanation (shown after the test)")] public string? Explanation { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ImagePath { get; set; }
}

public class ChangePasswordVm
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password), Display(Name = "New password")] public string NewPassword { get; set; } = "";
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."), DataType(DataType.Password), Display(Name = "Repeat new password")] public string ConfirmPassword { get; set; } = "";
}

public record LearnerRow(int Id, string FullName, string Username, bool IsActive, int Attempts,
                         double? Best, double? Last, double? Average, DateTime? LastAt, string Setup);
public record AttemptRow(int Id, string Learner, DateTime At, int Score, int Total, double Percent);
public record QuestionRow(int Id, string Text, int Times, double CorrectPercent);

public class ChartData
{
    public List<string> WeekLabels { get; set; } = new();
    public List<double?> WeekAvg { get; set; } = new();
    public List<int> WeekTests { get; set; } = new();
    public int PassCount { get; set; }
    public int FailCount { get; set; }
    public List<string> LearnerNames { get; set; } = new();
    public List<double> LearnerAvg { get; set; } = new();
    public List<string> CategoryNames { get; set; } = new();
    public List<double> CategoryPercent { get; set; } = new();
}

public class DashboardVm
{
    public string SchoolName { get; set; } = "";
    public string UserName { get; set; } = "";
    public int PassMark { get; set; }
    public int QuestionsPerTest { get; set; }
    public int SecondsPerQuestion { get; set; }
    public int LearnerCount { get; set; }
    public int ActiveQuestions { get; set; }
    public int TimeLimitSeconds{get; set;}
    public int AttemptCount { get; set; }
    public double AveragePercent { get; set; }
    public double PassRate { get; set; }
    public ChartData Charts { get; set; } = new();
    public List<LearnerRow> Learners { get; set; } = new();
    public List<AttemptRow> Recent { get; set; } = new();
    public List<QuestionRow> Hardest { get; set; } = new();
}

public class LearnerResultsVm
{
    public AppUser Learner { get; set; } = null!;
    public int PassMark { get; set; }
    public List<AttemptRow> Attempts { get; set; } = new();
}

public class LearnerHomeVm
{
    public string FullName { get; set; } = "";
    public int PassMark { get; set; }
    public int Available { get; set; }
    public int PerQuiz { get; set; }
    public int SecondsPerQuestion { get; set; }
    public bool HasOpenTest { get; set; }
    public List<AttemptRow> Attempts { get; set; } = new();
}

public record AnswerRow(int QuestionId, string Text, string OptionA, string OptionB, string OptionC, string OptionD,
                        string CorrectOption, string? Selected, bool IsCorrect, string? Explanation)
{
    public string OptionText(string letter) => letter switch { "A" => OptionA, "B" => OptionB, "C" => OptionC, _ => OptionD };
}

public class AttemptDetailVm
{
    public int AttemptId { get; set; }
    public string LearnerName { get; set; } = "";
    public DateTime TakenAt { get; set; }
    public int Score { get; set; }
    public int Total { get; set; }
    public double Percent { get; set; }
    public int PassMark { get; set; }
    public int? SecondsUsed { get; set; }
    public int TimeLimitSeconds { get; set; }
    public string BackUrl { get; set; } = "/";
    public string BackText { get; set; } = "Back";
    public List<AnswerRow> Rows { get; set; } = new();
}
