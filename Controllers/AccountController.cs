using System.Security.Claims;
using DrivingLessons.Data;
using DrivingLessons.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DrivingLessons.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<AppUser> _hasher;

    public AccountController(AppDbContext db, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    private IActionResult GoHome() =>
        User.IsInRole(Roles.Instructor)
            ? RedirectToAction("Dashboard", "Instructor")
            : RedirectToAction("Index", "Learner");

    private Task SignInUser(AppUser user, string schoolName)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new("FullName", user.FullName),
            new(ClaimTypes.Role, user.Role),
            new("SchoolId", user.SchoolId.ToString()),
            new("SchoolName", schoolName)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return GoHome();
        return View(new RegisterVm());
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        vm.Username = (vm.Username ?? "").Trim();
        if (ModelState.IsValid && await _db.Users.AnyAsync(u => u.Username == vm.Username))
            ModelState.AddModelError(nameof(vm.Username), "That username is already taken.");
        if (!ModelState.IsValid) return View(vm);

        var school = new DrivingSchool { Name = vm.SchoolName.Trim() };
        var user = new AppUser
        {
            FullName = vm.FullName.Trim(),
            Username = vm.Username,
            Role = Roles.Instructor,
            School = school
        };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        await SignInUser(user, school.Name);
        TempData["Ok"] = $"{school.Name} is ready. Add your questions, then create your learners.";
        return RedirectToAction("Dashboard", "Instructor");
    }

    // ---------------------------------------------------------------- log in / out
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return GoHome();
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string? username, string? password, string? returnUrl = null)
    {
        var name = (username ?? "").Trim();
        var user = await _db.Users.Include(u => u.School).FirstOrDefaultAsync(u => u.Username == name);

        if (user == null || !user.IsActive ||
            _hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
        {
            ViewBag.Error = "Wrong username or password.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        await SignInUser(user, user.School.Name);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return user.Role == Roles.Instructor
            ? RedirectToAction("Dashboard", "Instructor")
            : RedirectToAction("Index", "Learner");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult Denied() => View();

    [Authorize, HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _db.Users.FindAsync(User.GetUserId());
        if (user == null) return RedirectToAction(nameof(Login));

        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, vm.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(nameof(vm.CurrentPassword), "Current password is wrong.");
            return View(vm);
        }

        user.PasswordHash = _hasher.HashPassword(user, vm.NewPassword);
        await _db.SaveChangesAsync();
        TempData["Ok"] = "Password changed.";
        return GoHome();
    }
}
