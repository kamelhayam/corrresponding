using Domain.Enums;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly CorrespondenceDbContext _db;

    public HomeController(CorrespondenceDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        ViewBag.TotalCount = await _db.Correspondences.CountAsync(ct);
        ViewBag.PendingApprovalCount = await _db.Correspondences
            .CountAsync(c => c.Status == CorrespondenceStatus.PendingApproval, ct);
        ViewBag.UrgentOpenCount = await _db.Correspondences
            .CountAsync(c => c.Priority >= PriorityLevel.Urgent &&
                             c.Status != CorrespondenceStatus.Closed &&
                             c.Status != CorrespondenceStatus.Dispatched, ct);
        ViewBag.DispatchedCount = await _db.Correspondences
            .CountAsync(c => c.Status == CorrespondenceStatus.Dispatched, ct);

        var recentItems = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .OrderByDescending(c => c.CreatedAt)
            .Take(10)
            .ToListAsync(ct);

        return View(recentItems);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult SetLanguage(string culture, string? returnUrl = null)
    {
        var supported = new[] { "ar", "en", "fr" };
        var lang = supported.Contains(culture?.ToLowerInvariant())
            ? culture!.ToLowerInvariant()
            : "ar";

        // 1) كوكي مخصصة للغة الواجهة
        Response.Cookies.Append("AppLang", lang, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        // 2) كوكي ASP.NET Core القياسية للثقافة (لو بتستخدمي IStringLocalizer / Resources)
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(lang)),
            new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                Path = "/"
            });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction("Index", "Correspondence");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DismissSlaNotifications(string? returnUrl = null)
    {
        var nowUtc = DateTime.UtcNow.ToString("O");

        Response.Cookies.Append("SlaDismissedAtUtc", nowUtc, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
            return Ok(new { ok = true, dismissedAtUtc = nowUtc });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }


}