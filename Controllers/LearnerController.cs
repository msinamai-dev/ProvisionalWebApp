using DrivingLessons.Data;
using DrivingLessons.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DrivingLessons.Controllers;

[Authorize(Roles = Roles.Learner)]
public class LearnerController : Controller
{
    
    private const int GraceSeconds = 8;
    private static readonly string[] ValidOptions = { "A", "B", "C", "D" };

    private readonly AppDbContext _db;

    public LearnerController(AppDbContext db)
    {
        _db = db;
    }

    private record TestSettings(int QuestionsPerTest, int SecondsPerQuestion, int PassMarkPercent);

    private async Task<TestSettings> GetSettingsAsync(int learnerId, int schoolId)
    {
        var school = await _db.Set<DrivingSchool>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == schoolId);
        var learner = await _db.Set<AppUser>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == learnerId);

        var perTest = learner?.QuestionsPerTestOverride ?? school?.QuestionsPerTest ?? 10;
        var seconds = learner?.SecondsPerQuestionOverride ?? school?.SecondsPerQuestion ?? 1;
        var pass = school?.PassMarkPercent ?? 80;

        return new TestSettings(
            Math.Max(1, perTest),
            Math.Max(0, seconds),              
            Math.Clamp(pass, 1, 100));
    }

    private static bool IsExpired(QuizAttempt a, int graceSeconds = 0) =>
        a.TimeLimitSeconds > 0 &&
        (DateTime.UtcNow - a.TakenAt).TotalSeconds > a.TimeLimitSeconds + graceSeconds;

    private static int RemainingSeconds(QuizAttempt a)
    {
        if (a.TimeLimitSeconds <= 0) return -1;
        var left = a.TimeLimitSeconds - (DateTime.UtcNow - a.TakenAt).TotalSeconds;
        return (int)Math.Max(0, Math.Ceiling(left));
    }

    private static string? CleanOption(string? value)
    {
        var v = value?.Trim().ToUpperInvariant();
        return v != null && ValidOptions.Contains(v) ? v : null;
    }

    public async Task<IActionResult> Index()
    {
        var me = User.GetUserId();
        var sid = User.GetSchoolId();
        var settings = await GetSettingsAsync(me, sid);

        var attempts = await _db.Attempts.AsNoTracking()
            .Where(a => a.LearnerId == me && !a.InProgress)
            .OrderByDescending(a => a.TakenAt).ToListAsync();

        return View(new LearnerHomeVm
        {
            FullName = User.FindFirst("FullName")?.Value ?? "",
            PassMark = settings.PassMarkPercent,
            PerQuiz = settings.QuestionsPerTest,
            Available = await _db.Questions.CountAsync(q => q.IsActive && q.SchoolId == sid),
            Attempts = attempts.Select(a => new AttemptRow(a.Id, "", a.TakenAt, a.Score, a.Total, a.Percent)).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Quiz()
    {
        var me = User.GetUserId();
        var sid = User.GetSchoolId();

        var attempt = await _db.Attempts.Include(a => a.Answers)
            .Where(a => a.LearnerId == me && a.InProgress)
            .OrderByDescending(a => a.TakenAt)
            .FirstOrDefaultAsync();

        if (attempt != null && IsExpired(attempt))
        {
            // time ran out while the page was closed or being refreshed: mark what was saved
            await FinalizeAsync(attempt, me, sid, null);
            return RedirectToAction(nameof(Result), new { id = attempt.Id });
        }

        if (attempt == null)
        {
            var settings = await GetSettingsAsync(me, sid);

            var picked = await _db.Questions.AsNoTracking()
                .Where(q => q.IsActive && q.SchoolId == sid)
                .OrderBy(q => Guid.NewGuid()).Take(settings.QuestionsPerTest).ToListAsync();

            if (picked.Count == 0)
            {
                TempData["Err"] = "There are no questions yet. Ask your instructor.";
                return RedirectToAction(nameof(Index));
            }

            attempt = new QuizAttempt
            {
                LearnerId = me,
                TakenAt = DateTime.UtcNow,                                  
                Total = picked.Count,
                InProgress = true,
                TimeLimitSeconds = settings.SecondsPerQuestion * picked.Count 
            };
            foreach (var q in picked)
                attempt.Answers.Add(new AttemptAnswer { QuestionId = q.Id });

            _db.Attempts.Add(attempt);
            await _db.SaveChangesAsync();
        }

        var order = attempt.Answers.OrderBy(a => a.Id).Select(a => a.QuestionId).ToList();
        var byId = await _db.Questions.AsNoTracking()
            .Where(q => order.Contains(q.Id)).ToDictionaryAsync(q => q.Id);
        var questions = order.Where(byId.ContainsKey).Select(id => byId[id]).ToList();

        ViewBag.AttemptId = attempt.Id;
        ViewBag.RemainingSeconds = RemainingSeconds(attempt);  
        ViewBag.SavedAnswers = attempt.Answers
            .Where(a => a.Selected != null)
            .ToDictionary(a => a.QuestionId, a => a.Selected!);
        return View(questions);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAnswer(int attemptId, int questionId, string? option)
    {
        var me = User.GetUserId();
        var attempt = await _db.Attempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.LearnerId == me);

        if (attempt == null) return NotFound();
        if (!attempt.InProgress) return Json(new { ok = false, finished = true });
        if (IsExpired(attempt, GraceSeconds)) return Json(new { ok = false, expired = true });

        var row = attempt.Answers.FirstOrDefault(a => a.QuestionId == questionId);
        if (row == null) return BadRequest();

        row.Selected = CleanOption(option);
        await _db.SaveChangesAsync();
        return Json(new { ok = true });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Quiz(int attemptId, Dictionary<int, string>? answers)
    {
        var me = User.GetUserId();
        var sid = User.GetSchoolId();

        var attempt = await _db.Attempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.LearnerId == me);
        if (attempt == null) return RedirectToAction(nameof(Index));

        if (!attempt.InProgress) return RedirectToAction(nameof(Result), new { id = attempt.Id });


        var accept = !IsExpired(attempt, GraceSeconds);
        await FinalizeAsync(attempt, me, sid, accept ? (answers ?? new Dictionary<int, string>()) : null);

        return RedirectToAction(nameof(Result), new { id = attempt.Id });
    }

    private async Task FinalizeAsync(QuizAttempt attempt, int learnerId, int schoolId,
                                     Dictionary<int, string>? submitted)
    {
        var ids = attempt.Answers.Select(a => a.QuestionId).ToList();
        var correct = await _db.Questions.AsNoTracking()
            .Where(q => ids.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, q => q.CorrectOption);

        var score = 0;
        foreach (var row in attempt.Answers)
        {
            if (submitted != null && submitted.TryGetValue(row.QuestionId, out var chosen))
                row.Selected = CleanOption(chosen);

            row.IsCorrect = row.Selected != null
                            && correct.TryGetValue(row.QuestionId, out var right)
                            && row.Selected == right;
            if (row.IsCorrect) score++;
        }

        var used = (DateTime.UtcNow - attempt.TakenAt).TotalSeconds;
        if (attempt.TimeLimitSeconds > 0) used = Math.Min(used, attempt.TimeLimitSeconds);

        attempt.Score = score;
        attempt.Total = attempt.Answers.Count;
        attempt.SecondsUsed = (int)Math.Max(0, used);
        attempt.InProgress = false;
        await _db.SaveChangesAsync();

        await ApplyTimeReductionAsync(learnerId, schoolId);
    }

    private async Task ApplyTimeReductionAsync(int learnerId, int schoolId)
    {
        var learner = await _db.Set<AppUser>().FirstOrDefaultAsync(u => u.Id == learnerId);
        if (learner?.TargetSecondsPerQuestion is not int target ||
            learner.ReduceSecondsPerTest is not int step || step <= 0) return;

        var school = await _db.Set<DrivingSchool>().AsNoTracking().FirstOrDefaultAsync(s => s.Id == schoolId);
        var current = learner.SecondsPerQuestionOverride ?? school?.SecondsPerQuestion ?? 1;
        if (current <= target) return;

        learner.SecondsPerQuestionOverride = Math.Max(target, current - step);
        await _db.SaveChangesAsync();
    }


    public async Task<IActionResult> Result(int id)
    {
        var me = User.GetUserId();
        var sid = User.GetSchoolId();

      
        if (await _db.Attempts.AnyAsync(a => a.Id == id && a.LearnerId == me && a.InProgress))
            return RedirectToAction(nameof(Quiz));

        var settings = await GetSettingsAsync(me, sid);
        var vm = await AttemptDetailBuilder.BuildAsync(_db, id, settings.PassMarkPercent, sid, me);
        if (vm == null) return NotFound();

        vm.BackUrl = Url.Action(nameof(Index))!;
        vm.BackText = "Back to my tests";
        return View("~/Views/Shared/AttemptDetail.cshtml", vm);
    }
}
