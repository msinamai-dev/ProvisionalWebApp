using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DrivingLessons.Models;

public static class Roles
{
    public const string Instructor = "Instructor";
    public const string Learner = "Learner";
}

public class DrivingSchool
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    
    public int QuestionsPerTest { get; set; } = 10;
    public int SecondsPerQuestion { get; set; } = 1;    
    public int PassMarkPercent { get; set; } = 80;

    public List<AppUser> Users { get; set; } = new();
}

public class AppUser
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    public DrivingSchool School { get; set; } = null!;
    [Required, MaxLength(100)] public string FullName { get; set; } = "";
    [Required, MaxLength(50)] public string Username { get; set; } = "";
    [Required] public string PasswordHash { get; set; } = "";
    [Required, MaxLength(20)] public string Role { get; set; } = Roles.Learner;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CreatedById { get; set; }


    public int? QuestionsPerTestOverride { get; set; }
    public int? SecondsPerQuestionOverride { get; set; }   
    public int? TargetSecondsPerQuestion { get; set; }     
    public int? ReduceSecondsPerTest { get; set; }        

    public List<QuizAttempt> Attempts { get; set; } = new();
}

public class Question
{
    public int Id { get; set; }
    public int SchoolId { get; set; }
    [MaxLength(60)] public string Category { get; set; } = "General";
    [Required, MaxLength(500)] public string Text { get; set; } = "";
    [Required, MaxLength(250)] public string OptionA { get; set; } = "";
    [Required, MaxLength(250)] public string OptionB { get; set; } = "";
    [Required, MaxLength(250)] public string OptionC { get; set; } = "";
    [Required, MaxLength(250)] public string OptionD { get; set; } = "";
    [Required, MaxLength(1)] public string CorrectOption { get; set; } = "A";   
    [MaxLength(500)] public string? Explanation { get; set; }
    public bool IsActive { get; set; } = true;   
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ImagePath { get; set; }
    public int? CreatedById { get; set; }
}

public class QuizAttempt
{
    public int Id { get; set; }
    public int LearnerId { get; set; }
    public AppUser Learner { get; set; } = null!;
    public DateTime TakenAt { get; set; } = DateTime.UtcNow;
    public int Score { get; set; }
    public int Total { get; set; }
    public bool InProgress { get; set; }           
    public int TimeLimitSeconds { get; set; }       
    public int? SecondsUsed { get; set; }
    [NotMapped] public double Percent => Total == 0 ? 0 : Math.Round(Score * 100.0 / Total, 1);
    public List<AttemptAnswer> Answers { get; set; } = new();
}

public class AttemptAnswer
{
    public int Id { get; set; }
    public int AttemptId { get; set; }
    public QuizAttempt Attempt { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    [MaxLength(1)] public string? Selected { get; set; }
    public bool IsCorrect { get; set; }
}

public class QuizSettings
{
    public int Id { get; set; } = 1;
    public string SchoolName { get; set; } = "Driving School";
    public int QuestionsPerTest { get; set; } = 20;
    public int SecondsPerQuestion { get; set; } = 1;  
    public int PassMark { get; set; } = 80;
}
