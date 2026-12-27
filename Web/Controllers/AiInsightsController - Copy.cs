using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json;
using Web.Security;
namespace Web.Controllers;

[Authorize]
public class AiInsightsسController(
    CorrespondenceDbContext db,
    ICorrespondenceAiService aiService) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AiAnalyze)]
    public async Task<IActionResult> Index(int? correspondenceId, CancellationToken ct = default)
    {
        var insightsQuery = db.CorrespondenceAiInsights
            .AsNoTracking()
            .Include(x => x.Correspondence)
            .AsQueryable();

        if (correspondenceId is > 0)
            insightsQuery = insightsQuery.Where(x => x.CorrespondenceId == correspondenceId.Value);

        var insights = await insightsQuery
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);

        ViewBag.Correspondences = await db.Correspondences
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Take(200)
            .ToListAsync(ct);
        ViewBag.SelectedCorrespondenceId = correspondenceId;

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


    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }
}