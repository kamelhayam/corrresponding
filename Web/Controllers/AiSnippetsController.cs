using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using Web.Security;

namespace Web.Controllers;

[Authorize]
public class AiSnippetsController(
    CorrespondenceDbContext db,
    ILogger<AiSnippetsController> logger) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AiSnippetsManage)]
    public async Task<IActionResult> Index(
        string? category,
        string? language,
        string? search,
        CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();
        var deptId = GetCurrentDepartmentId();

        var query = db.Set<AiSnippet>()
            .AsNoTracking()
            .Where(s => s.OwnerEmpCode == empCode ||
                        (s.IsSharedWithDept && deptId.HasValue && s.DepartmentId == deptId.Value));

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(s => s.Category == category.Trim());

        if (!string.IsNullOrWhiteSpace(language))
            query = query.Where(s => s.Language == language.Trim().ToLowerInvariant());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s => s.TitleAr.Contains(term) || s.Body.Contains(term));
        }

        var items = await query
            .OrderByDescending(s => s.OwnerEmpCode == empCode)
            .ThenByDescending(s => s.CreatedAtUtc)
            .Take(200)
            .ToListAsync(ct);

        ViewBag.Category = category;
        ViewBag.Language = language;
        ViewBag.Search = search;

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.AiSnippetsManage)]
    public async Task<IActionResult> Create(AiSnippet model, CancellationToken ct = default)
    {
        var title = model.TitleAr?.Trim() ?? string.Empty;
        var body = model.Body?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            TempData["ErrorMessage"] = "عنوان القصاصة ونصها مطلوبان.";
            return RedirectToAction(nameof(Index));
        }

        var empCode = GetCurrentEmployeeCode();
        var deptId = GetCurrentDepartmentId();
        var lang = string.IsNullOrWhiteSpace(model.Language) ? "ar" : model.Language.Trim().ToLowerInvariant();
        if (lang is not ("ar" or "en" or "fr"))
            lang = "ar";

        var snippet = new AiSnippet
        {
            OwnerEmpCode = empCode,
            DepartmentId = model.IsSharedWithDept ? deptId : null,
            TitleAr = title.Length > 150 ? title[..150] : title,
            Category = string.IsNullOrWhiteSpace(model.Category) ? "Reply" : model.Category.Trim(),
            Language = lang,
            Body = body,
            IsSharedWithDept = model.IsSharedWithDept,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Set<AiSnippet>().Add(snippet);

        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = 0,
            EmpCode = empCode,
            Action = "AiSnippetCreated",
            Details = $"Snippet '{snippet.TitleAr}' ({snippet.Language}/{snippet.Category}) created.",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        logger.LogInformation("AI snippet {SnippetId} created by EmpCode {EmpCode}.", snippet.Id, empCode);
        TempData["SuccessMessage"] = "تم حفظ القصاصة في المكتبة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.AiSnippetsManage)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var snippet = await db.Set<AiSnippet>().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (snippet is null)
            return NotFound();

        var empCode = GetCurrentEmployeeCode();
        var isAdmin = User.IsInRole(AppRoles.Admin);
        if (!isAdmin && snippet.OwnerEmpCode != empCode)
            return Forbid();

        db.Set<AiSnippet>().Remove(snippet);

        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = 0,
            EmpCode = empCode,
            Action = "AiSnippetDeleted",
            Details = $"Snippet #{snippet.Id} ('{snippet.TitleAr}') deleted.",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = "تم حذف القصاصة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AiSnippetsManage)]
    public async Task<IActionResult> Picker(string? language = null, CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();
        var deptId = GetCurrentDepartmentId();

        var query = db.Set<AiSnippet>()
            .AsNoTracking()
            .Where(s => s.OwnerEmpCode == empCode ||
                        (s.IsSharedWithDept && deptId.HasValue && s.DepartmentId == deptId.Value));

        if (!string.IsNullOrWhiteSpace(language))
            query = query.Where(s => s.Language == language.Trim().ToLowerInvariant());

        var list = await query
            .OrderBy(s => s.Category)
            .ThenBy(s => s.TitleAr)
            .Take(100)
            .Select(s => new { s.Id, s.TitleAr, s.Category, s.Language, s.Body })
            .ToListAsync(ct);

        return Json(list);
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }

    private int? GetCurrentDepartmentId()
    {
        var claimValue = User.FindFirst("DeptId")?.Value;
        return int.TryParse(claimValue, out var deptId) && deptId > 0 ? deptId : null;
    }
}