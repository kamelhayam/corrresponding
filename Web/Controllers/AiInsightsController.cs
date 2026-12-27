using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Web.Data;
using Web.Security;

namespace Web.Controllers;

[Authorize]
public class AiInsightsController(
    CorrespondenceDbContext db,
    ICorrespondenceAiService aiService,
    ILogger<AiInsightsController> logger) : Controller
{
  


    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
    public async Task<IActionResult> Index(int? correspondenceId, CancellationToken ct = default)
    {
        var query = db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .AsQueryable();

        var correspondences = await query.Take(100).ToListAsync(ct);

        var selectedId = correspondenceId is > 0
            ? correspondenceId.Value
            : correspondences.FirstOrDefault()?.Id ?? 0;

        Correspondence? selected = null;
        List<CorrespondenceAiInsight> insights = [];

        if (selectedId > 0)
        {
            selected = await db.Correspondences
                .AsNoTracking()
                .Include(c => c.ExternalOrganization)
                .FirstOrDefaultAsync(c => c.Id == selectedId, ct);

            insights = await db.CorrespondenceAiInsights
                .AsNoTracking()
                .Where(x => x.CorrespondenceId == selectedId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .ThenByDescending(x => x.Id)
                .ToListAsync(ct);
        }

        ViewBag.Correspondences = correspondences;
        ViewBag.SelectedCorrespondence = selected;
        ViewBag.CorrespondenceId = selectedId;

        return View(insights);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
    public async Task<IActionResult> Analyze(int correspondenceId, bool applySuggestions = false, CancellationToken ct = default)
    {
        var correspondence = await db.Correspondences
            .Include(c => c.ExternalOrganization)
            .FirstOrDefaultAsync(c => c.Id == correspondenceId, ct);

        if (correspondence is null)
            return NotFound();

        var empCode = GetCurrentEmployeeCode();
        var result = await aiService.AnalyzeAsync(correspondence, ct);

        var insight = new CorrespondenceAiInsight
        {
            CorrespondenceId = correspondence.Id,
            SummaryAr = result.SummaryAr,
            ExecutiveBriefAr = $"الحالة: {correspondence.Status} | الجهة: {correspondence.ExternalOrganization?.NameAr ?? "داخلي"} | المزود: {result.Provider}.",
            SuggestedClassification = result.SuggestedClassification.ToString(),
            SuggestedPriority = result.SuggestedPriority.ToString(),
            SuggestedDepartmentHint = result.SuggestedDepartmentHint,
            SuggestedDepartmentId = result.SuggestedDepartmentId,
            ConfidencePercent = result.ConfidencePercent,
            ExtractedActionItems = string.Join(" | ", result.ActionItems),
            KeywordsJson = JsonSerializer.Serialize(result.Keywords),
            RiskFlagsJson = JsonSerializer.Serialize(result.RiskFlags),
            DraftReplyAr = result.DraftReplyAr,
            Provider = result.Provider,
            RequestedByEmpCode = empCode,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CorrespondenceAiInsights.Add(insight);

        if (applySuggestions)
        {
            correspondence.Classification = result.SuggestedClassification;
            if (result.SuggestedPriority > correspondence.Priority)
                correspondence.Priority = result.SuggestedPriority;
        }

        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = empCode,
            Action = "AiAnalyzed",
            Details = $"AI ({result.Provider}) suggested {result.SuggestedClassification}/{result.SuggestedPriority} (Apply={applySuggestions})",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = "تم توليد الملخص والتصنيف المقترح وحفظه في السجل.";
        return RedirectToAction(nameof(Index), new { correspondenceId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.TasksManage)]
    public async Task<IActionResult> CreateTaskFromInsight(
            int insightId,
            int? assignedToEmpCode,
            DateTime? dueDate,
            CancellationToken ct = default)
    {
        var insight = await db.CorrespondenceAiInsights
            .Include(x => x.Correspondence)
            .FirstOrDefaultAsync(x => x.Id == insightId, ct);

        if (insight is null)
            return NotFound();

        var empCode = GetCurrentEmployeeCode();
        var targetEmpCode = assignedToEmpCode is > 0
            ? assignedToEmpCode.Value
            : insight.Correspondence?.CurrentAssignedEmpCode ?? empCode;

        var firstActionItem = string.IsNullOrWhiteSpace(insight.ExtractedActionItems)
            ? $"متابعة المعاملة {insight.Correspondence?.ReferenceNumber}"
            : insight.ExtractedActionItems.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];

        var priority = Enum.TryParse<PriorityLevel>(insight.SuggestedPriority, ignoreCase: true, out var parsedPriority)
            ? parsedPriority
            : PriorityLevel.Normal;

        var task = new CorrespondenceTask
        {
            Title = firstActionItem.Length > 200 ? firstActionItem[..200] : firstActionItem,
            Description = string.IsNullOrWhiteSpace(insight.DraftReplyAr)
                ? insight.SummaryAr
                : $"{insight.SummaryAr}\n\nمسودة الرد المقترحة:\n{insight.DraftReplyAr}",
            CorrespondenceId = insight.CorrespondenceId,
            AssignedToEmpCode = targetEmpCode,
            AssignedToDepartmentId = insight.SuggestedDepartmentId ?? insight.Correspondence?.CurrentDepartmentId,
            CreatedByEmpCode = empCode,
            Priority = priority,
            Status = "Open",
            DueDate = dueDate ?? insight.Correspondence?.DueDate ?? DateTime.UtcNow.AddDays(3),
            CreatedAtUtc = DateTime.UtcNow
        };

        db.CorrespondenceTasks.Add(task);

        //db.InternalChatMessages.Add(new InternalChatMessage
        //{
        //    CorrespondenceId = insight.CorrespondenceId,
        //    SenderEmpCode = empCode,
        //    MessageText = $"تم إنشاء مهمة متابعة من التحليل الذكي: «{task.Title}» (المسؤول: {targetEmpCode}).",
        //    IsSystemMessage = true,
        //    SentAtUtc = DateTime.UtcNow
        //});

        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = insight.CorrespondenceId,
            EmpCode = empCode,
            Action = "TaskCreatedFromAi",
            Details = $"Insight #{insight.Id} converted to task '{task.Title}' for EmpCode {targetEmpCode}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = "تم إنشاء مهمة متابعة من مخرجات التحليل الذكي.";
        return RedirectToAction("Index", "Tasks", new { assignedToEmpCode = targetEmpCode });
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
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
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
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
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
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