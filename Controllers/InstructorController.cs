using DrivingLessons.Data;
using DrivingLessons.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DrivingLessons.Controllers;

[Authorize(Roles = Roles.Instructor)]
public class InstructorController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<AppUser> _hasher;

    public InstructorController(AppDbContext db, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    private int SchoolId => User.GetSchoolId();

    private Task<DrivingSchool> GetSchool()
    {
        var sid = SchoolId;
        return _db.Schools.AsNoTracking().FirstAsync(s => s.Id == sid);
    }

 
    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var sid = SchoolId;
        var s = await GetSchool();
        return View(new SettingsVm
        {
            QuestionsPerTest = s.QuestionsPerTest,
            SecondsPerQuestion = s.SecondsPerQuestion,
            PassMarkPercent = s.PassMarkPercent,
            ActiveQuestions = await _db.Questions.CountAsync(q => q.SchoolId == sid && q.IsActive)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(SettingsVm vm)
    {
        var sid = SchoolId;
        vm.ActiveQuestions = await _db.Questions.CountAsync(q => q.SchoolId == sid && q.IsActive);
        if (!ModelState.IsValid) return View(vm);

        var s = await _db.Schools.FirstAsync(x => x.Id == sid);
        s.QuestionsPerTest = vm.QuestionsPerTest;
        s.SecondsPerQuestion = vm.SecondsPerQuestion;
        s.PassMarkPercent = vm.PassMarkPercent;
        await _db.SaveChangesAsync();

        TempData["Ok"] = "Test settings saved. They apply to tests that learners start from now on.";
        return RedirectToAction(nameof(Dashboard));
    }


    private static string Describe(AppUser l, DrivingSchool s)
    {
        var q = l.QuestionsPerTestOverride ?? s.QuestionsPerTest;
        var m = l.SecondsPerQuestionOverride ?? s.SecondsPerQuestion;
        var text = $"{q} questions, " + (m == 0 ? "no time limit" : $"{m} min per question");
        if (l.TargetSecondsPerQuestion != null && l.ReduceSecondsPerTest != null && m > l.TargetSecondsPerQuestion)
            text += $", down to {l.TargetSecondsPerQuestion} (-{l.ReduceSecondsPerTest} per test)";
        var custom = l.QuestionsPerTestOverride != null || l.SecondsPerQuestionOverride != null;
        return custom ? text : text + " (default)";
    }

    private async Task<List<LearnerRow>> BuildLearnerRows()
    {
        var sid = SchoolId;
        var school = await GetSchool();
        var learners = await _db.Users.AsNoTracking()
            .Where(u => u.SchoolId == sid && u.Role == Roles.Learner).OrderBy(u => u.FullName).ToListAsync();
        var attempts = await _db.Attempts.AsNoTracking()
            .Where(a => a.Learner.SchoolId == sid && !a.InProgress).OrderBy(a => a.TakenAt).ToListAsync();

        return learners.Select(l =>
        {
            var mine = attempts.Where(a => a.LearnerId == l.Id).ToList();
            return new LearnerRow(l.Id, l.FullName, l.Username, l.IsActive, mine.Count,
                mine.Count > 0 ? mine.Max(a => a.Percent) : null,
                mine.Count > 0 ? mine[^1].Percent : null,
                mine.Count > 0 ? Math.Round(mine.Average(a => a.Percent), 0) : null,
                mine.Count > 0 ? mine[^1].TakenAt : null,
                Describe(l, school));
        }).ToList();
    }

    public async Task<IActionResult> Dashboard()
    {
        var sid = SchoolId;
        var school = await GetSchool();
        var pass = school.PassMarkPercent;

        var attempts = await _db.Attempts.AsNoTracking().Include(a => a.Learner)
            .Where(a => a.Learner.SchoolId == sid && !a.InProgress).OrderByDescending(a => a.TakenAt).ToListAsync();
        var learnerRows = await BuildLearnerRows();

       
        var perQuestion = await _db.AttemptAnswers.Where(x => x.Question.SchoolId == sid && !x.Attempt.InProgress)
            .GroupBy(x => x.QuestionId)
            .Select(g => new { QuestionId = g.Key, Times = g.Count(), Correct = g.Count(x => x.IsCorrect) })
            .ToListAsync();
        var perCategory = await _db.AttemptAnswers.Where(x => x.Question.SchoolId == sid && !x.Attempt.InProgress)
            .GroupBy(x => x.Question.Category)
            .Select(g => new { Category = g.Key, Times = g.Count(), Correct = g.Count(x => x.IsCorrect) })
            .ToListAsync();
        var texts = await _db.Questions.AsNoTracking().Where(q => q.SchoolId == sid)
            .ToDictionaryAsync(q => q.Id, q => q.Text);

        // charts
        var charts = new ChartData();
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        for (var i = 7; i >= 0; i--)
        {
            var start = monday.AddDays(-7 * i);
            var end = start.AddDays(7);
            var inWeek = attempts.Where(a => { var t = a.TakenAt.ToLocalTime(); return t >= start && t < end; }).ToList();
            charts.WeekLabels.Add(start.ToString("dd MMM"));
            charts.WeekTests.Add(inWeek.Count);
            charts.WeekAvg.Add(inWeek.Count > 0 ? Math.Round(inWeek.Average(a => a.Percent), 0) : null);
        }
        charts.PassCount = attempts.Count(a => a.Percent >= pass);
        charts.FailCount = attempts.Count - charts.PassCount;
        foreach (var l in learnerRows.Where(r => r.Average != null).OrderByDescending(r => r.Average).Take(10))
        {
            charts.LearnerNames.Add(l.FullName);
            charts.LearnerAvg.Add(l.Average!.Value);
        }
        foreach (var c in perCategory.OrderBy(c => c.Category))
        {
            charts.CategoryNames.Add(c.Category);
            charts.CategoryPercent.Add(Math.Round(c.Correct * 100.0 / c.Times, 0));
        }

        var vm = new DashboardVm
        {
            SchoolName = User.FindFirst("SchoolName")?.Value ?? "",
            UserName = User.FindFirst("FullName")?.Value ?? "",
            PassMark = pass,
            QuestionsPerTest = school.QuestionsPerTest,
            SecondsPerQuestion = school.SecondsPerQuestion,
            LearnerCount = learnerRows.Count(r => r.IsActive),
            ActiveQuestions = await _db.Questions.CountAsync(q => q.SchoolId == sid && q.IsActive),
            AttemptCount = attempts.Count,
            AveragePercent = attempts.Count > 0 ? Math.Round(attempts.Average(a => a.Percent), 0) : 0,
            PassRate = attempts.Count > 0 ? Math.Round(charts.PassCount * 100.0 / attempts.Count, 0) : 0,
            Charts = charts,
            TimeLimitSeconds = school.SecondsPerQuestion == 0
            ? 0
            : school.QuestionsPerTest * school.SecondsPerQuestion,
            Learners = learnerRows,
            Recent = attempts.Take(8).Select(a => new AttemptRow(a.Id, a.Learner.FullName, a.TakenAt, a.Score, a.Total, a.Percent)).ToList(),
            Hardest = perQuestion.Where(s => s.Times >= 3 && texts.ContainsKey(s.QuestionId))
                .Select(s => new QuestionRow(s.QuestionId, texts[s.QuestionId], s.Times, Math.Round(s.Correct * 100.0 / s.Times, 0)))
                .OrderBy(r => r.CorrectPercent).Take(5).ToList()
        };
        return View(vm);
    }

   
    public async Task<IActionResult> Learners()
    {
        ViewBag.PassMark = (await GetSchool()).PassMarkPercent;
        return View(await BuildLearnerRows());
    }

    [HttpGet]
    public IActionResult NewLearner() => View(new NewLearnerVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NewLearner(NewLearnerVm vm)
    {
        vm.Username = (vm.Username ?? "").Trim();
        if (ModelState.IsValid && await _db.Users.AnyAsync(u => u.Username == vm.Username))
            ModelState.AddModelError(nameof(vm.Username), "That username is already taken.");
        if (!ModelState.IsValid) return View(vm);

        var u = new AppUser
        {
            SchoolId = SchoolId,                      
            FullName = vm.FullName.Trim(),
            Username = vm.Username,
            Role = Roles.Learner,
            CreatedById = User.GetUserId()
        };
        u.PasswordHash = _hasher.HashPassword(u, vm.Password);
        _db.Users.Add(u);
        await _db.SaveChangesAsync();

        TempData["Ok"] = $"Account created for {u.FullName}. Give them the username and the temporary password.";
        return RedirectToAction(nameof(Learners));
    }

    private Task<AppUser?> FindLearner(int id)
    {
        var sid = SchoolId;
        return _db.Users.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == sid && x.Role == Roles.Learner);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLearner(int id)
    {
        var u = await FindLearner(id);
        if (u != null)
        {
            u.IsActive = !u.IsActive;
            await _db.SaveChangesAsync();
            TempData["Ok"] = u.IsActive ? $"{u.FullName} can log in again." : $"{u.FullName} can no longer log in. Results are kept.";
        }
        return RedirectToAction(nameof(Learners));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, string? newPassword)
    {
        var u = await FindLearner(id);
        if (u == null) return RedirectToAction(nameof(Learners));

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            TempData["Err"] = "The new password must be at least 6 characters.";
            return RedirectToAction(nameof(Learners));
        }
        u.PasswordHash = _hasher.HashPassword(u, newPassword);
        await _db.SaveChangesAsync();
        TempData["Ok"] = $"New password set for {u.FullName}.";
        return RedirectToAction(nameof(Learners));
    }

    //  per-learner test settings
    private static LearnerSettingsVm ToVm(AppUser l, DrivingSchool s) => new()
    {
        Id = l.Id,
        FullName = l.FullName,
        UseDefaultQuestions = l.QuestionsPerTestOverride == null,
        QuestionsPerTest = l.QuestionsPerTestOverride ?? s.QuestionsPerTest,
        UseDefaultTime = l.SecondsPerQuestionOverride == null,
        SecondsPerQuestion = l.SecondsPerQuestionOverride ?? s.SecondsPerQuestion,
        ReduceTime = l.ReduceSecondsPerTest != null && l.TargetSecondsPerQuestion != null,
        ReduceBySeconds = l.ReduceSecondsPerTest,
        TargetSeconds = l.TargetSecondsPerQuestion,
        DefaultQuestions = s.QuestionsPerTest,
        DefaultSeconds = s.SecondsPerQuestion
    };

    [HttpGet]
    public async Task<IActionResult> LearnerSettings(int id)
    {
        var l = await FindLearner(id);
        if (l == null) return NotFound();
        return View(ToVm(l, await GetSchool()));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LearnerSettings(LearnerSettingsVm vm)
    {
        var l = await FindLearner(vm.Id);
        if (l == null) return NotFound();
        var s = await GetSchool();
        vm.FullName = l.FullName;
        vm.DefaultQuestions = s.QuestionsPerTest;
        vm.DefaultSeconds = s.SecondsPerQuestion;

        var reduce = !vm.UseDefaultTime && vm.ReduceTime;
        if (reduce)
        {
            if (vm.SecondsPerQuestion <= 0)
                ModelState.AddModelError(nameof(vm.SecondsPerQuestion), "Set the starting seconds per question to reduce it.");
            if (vm.ReduceBySeconds is null or < 1 or > 60)
                ModelState.AddModelError(nameof(vm.ReduceBySeconds), "Enter 1 to 300 seconds.");
            if (vm.TargetSeconds is null or < 1 or > 120)
                ModelState.AddModelError(nameof(vm.TargetSeconds), "Enter 5 to 600 seconds.");
            else if (vm.TargetSeconds >= vm.SecondsPerQuestion)
                ModelState.AddModelError(nameof(vm.TargetSeconds), "The target must be lower than the starting time.");
        }
        if (!ModelState.IsValid) return View(vm);

        l.QuestionsPerTestOverride = vm.UseDefaultQuestions ? null : vm.QuestionsPerTest;
        if (vm.UseDefaultTime)
        {
            l.SecondsPerQuestionOverride = null;
            l.TargetSecondsPerQuestion = null;
            l.ReduceSecondsPerTest = null;
        }
        else
        {
            l.SecondsPerQuestionOverride = vm.SecondsPerQuestion;
            l.ReduceSecondsPerTest = reduce ? vm.ReduceBySeconds : null;
            l.TargetSecondsPerQuestion = reduce ? vm.TargetSeconds : null;
        }
        await _db.SaveChangesAsync();

        TempData["Ok"] = $"Test settings saved for {l.FullName}.";
        return RedirectToAction(nameof(Learners));
    }

    //results
    public async Task<IActionResult> LearnerResults(int id)
    {
        var sid = SchoolId;
        var learner = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id && u.SchoolId == sid && u.Role == Roles.Learner);
        if (learner == null) return NotFound();

        var attempts = await _db.Attempts.AsNoTracking().Where(a => a.LearnerId == id && !a.InProgress)
            .OrderByDescending(a => a.TakenAt).ToListAsync();

        return View(new LearnerResultsVm
        {
            Learner = learner,
            PassMark = (await GetSchool()).PassMarkPercent,
            Attempts = attempts.Select(a => new AttemptRow(a.Id, learner.FullName, a.TakenAt, a.Score, a.Total, a.Percent)).ToList()
        });
    }

    public async Task<IActionResult> AttemptDetail(int id)
    {
        var vm = await AttemptDetailBuilder.BuildAsync(_db, id, (await GetSchool()).PassMarkPercent, SchoolId);
        if (vm == null) return NotFound();

        var learnerId = await _db.Attempts.Where(a => a.Id == id).Select(a => a.LearnerId).FirstAsync();
        vm.BackUrl = Url.Action(nameof(LearnerResults), new { id = learnerId })!;
        vm.BackText = "Back to results";
        return View("~/Views/Shared/AttemptDetail.cshtml", vm);
    }

    // questions
    public async Task<IActionResult> Questions()
    {
        var sid = SchoolId;
        var list = await _db.Questions.AsNoTracking().Where(q => q.SchoolId == sid)
            .OrderByDescending(q => q.IsActive).ThenBy(q => q.Category).ThenBy(q => q.Id).ToListAsync();
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> EditQuestion(int? id)
    {
        if (id == null) return View(new QuestionVm());

        var sid = SchoolId;
        var q = await _db.Questions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == sid);
        if (q == null) return NotFound();
        return View(new QuestionVm
        {
            Id = q.Id, Category = q.Category, Text = q.Text,
            OptionA = q.OptionA, OptionB = q.OptionB, OptionC = q.OptionC, OptionD = q.OptionD,
            CorrectOption = q.CorrectOption, Explanation = q.Explanation, IsActive = q.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditQuestion(QuestionVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var sid = SchoolId;
        Question? q;
        if (vm.Id == null)
        {
            q = new Question { SchoolId = sid, CreatedById = User.GetUserId() };
            _db.Questions.Add(q);
        }
        else
        {
            q = await _db.Questions.FirstOrDefaultAsync(x => x.Id == vm.Id && x.SchoolId == sid);
            if (q == null) return NotFound();
        }

        q.Category = vm.Category.Trim();
        q.Text = vm.Text.Trim();
        q.OptionA = vm.OptionA.Trim();
        q.OptionB = vm.OptionB.Trim();
        q.OptionC = vm.OptionC.Trim();
        q.OptionD = vm.OptionD.Trim();
        q.CorrectOption = vm.CorrectOption;
        q.Explanation = string.IsNullOrWhiteSpace(vm.Explanation) ? null : vm.Explanation.Trim();
        q.IsActive = vm.IsActive;
        await _db.SaveChangesAsync();

        TempData["Ok"] = "Question saved.";
        return RedirectToAction(nameof(Questions));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleQuestion(int id)
    {
        var sid = SchoolId;
        var q = await _db.Questions.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == sid);
        if (q != null)
        {
            q.IsActive = !q.IsActive;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Questions));
    }
}
