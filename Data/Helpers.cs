using System.Security.Claims;
using DrivingLessons.Models;
using Microsoft.EntityFrameworkCore;

namespace DrivingLessons.Data;

public static class ClaimsExtensions
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static int GetSchoolId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue("SchoolId")!);
}

public static class AttemptDetailBuilder
{
 
    public static async Task<AttemptDetailVm?> BuildAsync(AppDbContext db, int attemptId, int passMark, int schoolId, int? onlyLearnerId = null)
    {
        var q = db.Attempts.AsNoTracking()
            .Include(a => a.Learner)
            .Include(a => a.Answers).ThenInclude(x => x.Question)
            .Where(a => a.Id == attemptId && a.Learner.SchoolId == schoolId);
        if (onlyLearnerId.HasValue) q = q.Where(a => a.LearnerId == onlyLearnerId.Value);

        var a = await q.FirstOrDefaultAsync();
        if (a == null) return null;

        return new AttemptDetailVm
        {
            AttemptId = a.Id,
            LearnerName = a.Learner.FullName,
            TakenAt = a.TakenAt,
            Score = a.Score,
            Total = a.Total,
            Percent = a.Percent,
            PassMark = passMark,
            Rows = a.Answers.OrderBy(x => x.Id).Select(x => new AnswerRow(
                x.QuestionId, x.Question.Text, x.Question.OptionA, x.Question.OptionB, x.Question.OptionC,
                x.Question.OptionD, x.Question.CorrectOption, x.Selected, x.IsCorrect, x.Question.Explanation)).ToList()
        };
    }
}
