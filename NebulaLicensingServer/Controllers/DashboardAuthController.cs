using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NebulaLicensingServer.Persistence;
using NebulaLicensingServer.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using NebulaLicensingServer.Interfaces;
using NebulaLicensingServer.ViewModels;

namespace NebulaLicensingServer.Controllers;

public class DashboardAuthController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IAuditLogService _auditLogService;

    public DashboardAuthController(ApplicationDbContext db, IAuditLogService auditLogService)
    {
        _db = db;
        _auditLogService = auditLogService;
    }

    [HttpGet("/Login")]
    public IActionResult Login()
    {
        return View(new LoginViewModel());
    }

    [HttpPost("/Login")]
    [EnableRateLimiting("administrator-auth")]
    [RequestSizeLimit(16384)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var admin = string.IsNullOrWhiteSpace(model.Username) || model.Username.Length > 256
            ? null
            : await _db.Admins.AsNoTracking().SingleOrDefaultAsync(a => a.Username == model.Username, HttpContext.RequestAborted);

        if (admin is null || admin.IsDisabled || admin.Role != "Administrator"
            || string.IsNullOrEmpty(model.Password) || Encoding.UTF8.GetByteCount(model.Password) > 72
            || !BCrypt.Net.BCrypt.Verify(model.Password, admin.PasswordHash))
        {
            model.Error = "Invalid username or password.";
            return View(model);
        }

        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
                new Claim(ClaimTypes.Name, admin.Username),
                new Claim(ClaimTypes.Role, admin.Role),
                new Claim(AdminSession.StampClaim, AdminSession.Stamp(admin))
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal);

        await _auditLogService.LogAsync("Administrator Login", admin.Username, null, "Success", HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken: HttpContext.RequestAborted);

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost("/Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);

        await _auditLogService.LogAsync("Administrator Logout", User.Identity?.Name, null, "Success", HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken: HttpContext.RequestAborted);

        return RedirectToAction(nameof(Login));
    }
}
