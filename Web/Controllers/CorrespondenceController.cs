using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Web.Controllers;

public class CorrespondenceController : Controller
{
    private readonly CorrespondenceDbContext _db;
    private readonly ICorrespondenceService _correspondenceService;
    private readonly IWebHostEnvironment _env;

    public CorrespondenceController(
        CorrespondenceDbContext db,
        ICorrespondenceService correspondenceService,
        IWebHostEnvironment env)
    {
        _db = db;
        _correspondenceService = correspondenceService;
        _env = env;
    }

    // GET: /Correspondence
    public async Task<IActionResult> Index(
        CorrespondenceDirection? direction,
        CorrespondenceStatus? status,
        SecurityClassification? classification,
        PriorityLevel? priority,
        int? organizationId,
        string? search,
        CancellationToken ct = default)
    {
        var query = _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .AsQueryable();

        if (direction.HasValue)
            query = query.Where(c => c.Direction == direction.Value);

        if (status.HasValue)
            query = query.Where(c => c.Status == status.Value);

        if (classification.HasValue)
            query = query.Where(c => c.Classification == classification.Value);

        if (priority.HasValue)
            query = query.Where(c => c.Priority == priority.Value);

        if (organizationId.HasValue)
            query = query.Where(c => c.ExternalOrganizationId == organizationId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.ReferenceNumber.Contains(term) ||
                (c.ExternalReferenceNumber != null && c.ExternalReferenceNumber.Contains(term)) ||
                c.SubjectAr.Contains(term) ||
                (c.SubjectEn != null && c.SubjectEn.Contains(term)) ||
                (c.SubjectFr != null && c.SubjectFr.Contains(term)));
        }

        var items = await query
            .OrderByDescending(c => c.Priority)
            .ThenByDescending(c => c.CreatedAt)
            .Take(250)
            .ToListAsync(ct);

        await PopulateOrganizationsAsync(ct);
        ViewBag.Direction = direction;
        ViewBag.Status = status;
        ViewBag.Classification = classification;
        ViewBag.Priority = priority;
        ViewBag.OrganizationId = organizationId;
        ViewBag.Search = search;

        return View(items);
    }

    // GET: /Correspondence/MyInbox
    public async Task<IActionResult> MyInbox(CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();

        var assignedItems = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.CurrentAssignedEmpCode == empCode && c.Status != CorrespondenceStatus.Closed)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.DueDate ?? DateTime.MaxValue)
            .ToListAsync(ct);

        var pendingApprovalItems = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.Status == CorrespondenceStatus.PendingApproval)
            .OrderByDescending(c => c.Priority)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

        var overdueItems = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.DueDate.HasValue &&
                        c.DueDate.Value < DateTime.UtcNow &&
                        c.Status != CorrespondenceStatus.Dispatched &&
                        c.Status != CorrespondenceStatus.Closed)
            .OrderBy(c => c.DueDate)
            .ToListAsync(ct);

        ViewBag.PendingApprovals = pendingApprovalItems;
        ViewBag.OverdueItems = overdueItems;
        ViewBag.CurrentEmpCode = empCode;

        return View(assignedItems);
    }

    // GET: /Correspondence/Details/5
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var item = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Include(c => c.Actions)
            .Include(c => c.Recipients)
                .ThenInclude(r => r.ExternalOrganization)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (item == null)
            return NotFound();

        var attachments = await _db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .OrderByDescending(a => a.UploadedAt)
            .ToListAsync(ct);

        var auditLogs = await _db.CorrespondenceAuditLogs
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(ct);

        var linkedItems = await _db.Correspondences
            .AsNoTracking()
            .Where(c => c.ParentCorrespondenceId == id || (item.ParentCorrespondenceId.HasValue && c.Id == item.ParentCorrespondenceId.Value))
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        ViewBag.Attachments = attachments;
        ViewBag.AuditLogs = auditLogs;
        ViewBag.LinkedItems = linkedItems;

        return View(item);
    }

    // GET: /Correspondence/CreateIncoming
    public async Task<IActionResult> CreateIncoming(CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);
        return View(new Correspondence
        {
            Direction = CorrespondenceDirection.Incoming,
            DocumentType = DiplomaticDocumentType.NoteVerbale,
            Classification = SecurityClassification.Restricted,
            Priority = PriorityLevel.Normal,
            Language = "ar"
        });
    }

    // POST: /Correspondence/CreateIncoming
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateIncoming(
        Correspondence model,
        int targetDepartmentId,
        int? targetEmpCode,
        string? initialInstructions,
        List<IFormFile>? files,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        if (!ModelState.IsValid)
        {
            await PopulateOrganizationsAsync(ct);
            return View(model);
        }

        var currentEmpCode = GetCurrentEmployeeCode();
        var created = await _correspondenceService.RegisterIncomingExternalAsync(
            model,
            targetDepartmentId,
            targetEmpCode,
            initialInstructions,
            currentEmpCode,
            ct);

        if (files is { Count: > 0 })
        {
            await _correspondenceService.AddAttachmentsAsync(
                created.Id,
                files,
                "مرفقات القيد الوارد",
                currentEmpCode,
                GetStorageRootPath(),
                ct);
        }

        TempData["SuccessMessage"] = $"تم قيد الوارد الخارجي برقم: {created.ReferenceNumber}";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    // GET: /Correspondence/CreateOutgoingDraft
    public async Task<IActionResult> CreateOutgoingDraft(int? replyToId = null, CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);

        Correspondence? parent = null;
        if (replyToId.HasValue)
        {
            parent = await _db.Correspondences
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == replyToId.Value, ct);
        }

        return View(new Correspondence
        {
            Direction = CorrespondenceDirection.Outgoing,
            DocumentType = DiplomaticDocumentType.NoteVerbale,
            Classification = parent?.Classification ?? SecurityClassification.Restricted,
            Priority = parent?.Priority ?? PriorityLevel.Normal,
            ExternalOrganizationId = parent?.ExternalOrganizationId,
            ParentCorrespondenceId = parent?.Id,
            SubjectAr = parent != null ? $"ردًا على ({parent.ReferenceNumber}): {parent.SubjectAr}" : string.Empty,
            Language = parent?.Language ?? "ar"
        });
    }

    // POST: /Correspondence/CreateOutgoingDraft
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOutgoingDraft(
        Correspondence model,
        int[]? copyToOrgIds,
        List<IFormFile>? files,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        if (!ModelState.IsValid)
        {
            await PopulateOrganizationsAsync(ct);
            return View(model);
        }

        var currentEmpCode = GetCurrentEmployeeCode();
        var created = await _correspondenceService.CreateOutgoingDraftAsync(
            model,
            copyToOrgIds ?? Array.Empty<int>(),
            currentEmpCode,
            ct);

        if (files is { Count: > 0 })
        {
            await _correspondenceService.AddAttachmentsAsync(
                created.Id,
                files,
                "مرفقات مسودة الصادر",
                currentEmpCode,
                GetStorageRootPath(),
                ct);
        }

        TempData["SuccessMessage"] = $"تم إنشاء مسودة الصادر الخارجي: {created.ReferenceNumber}";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    // GET: /Correspondence/CreateInternalMemo
    public IActionResult CreateInternalMemo(int? parentId = null, bool isCircular = false)
    {
        return View(new Correspondence
        {
            Direction = isCircular ? CorrespondenceDirection.Circular : CorrespondenceDirection.Internal,
            DocumentType = isCircular ? DiplomaticDocumentType.Circular : DiplomaticDocumentType.InternalMemo,
            Classification = SecurityClassification.Restricted,
            Priority = PriorityLevel.Normal,
            ParentCorrespondenceId = parentId,
            Language = "ar"
        });
    }

    // POST: /Correspondence/CreateInternalMemo
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateInternalMemo(
        Correspondence model,
        string? targetDepartmentIdsCsv,
        string? targetEmpCodesCsv,
        RoutingActionType actionType,
        string? instructions,
        bool requiresDirectorApproval,
        List<IFormFile>? files,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        if (!ModelState.IsValid)
            return View(model);

        var deptIds = ParseIntCsv(targetDepartmentIdsCsv);
        var empCodes = ParseIntCsv(targetEmpCodesCsv);
        var currentEmpCode = GetCurrentEmployeeCode();

        var created = await _correspondenceService.SendInternalMemoAsync(
            model,
            deptIds,
            empCodes,
            actionType,
            instructions,
            requiresDirectorApproval,
            currentEmpCode,
            ct);

        if (files is { Count: > 0 })
        {
            await _correspondenceService.AddAttachmentsAsync(
                created.Id,
                files,
                "مرفقات المذكرة الداخلية",
                currentEmpCode,
                GetStorageRootPath(),
                ct);
        }

        TempData["SuccessMessage"] = $"تم إرسال المذكرة / التعميم برقم: {created.ReferenceNumber}";
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    // POST: /Correspondence/RouteAction
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RouteAction(
        int correspondenceId,
        int? fromDeptId,
        int? toDeptId,
        int? toEmpCode,
        RoutingActionType actionType,
        string? instructions,
        DateTime? dueDate,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        await _correspondenceService.RouteCorrespondenceAsync(
            correspondenceId,
            currentEmpCode,
            fromDeptId,
            toDeptId,
            toEmpCode,
            actionType,
            instructions,
            dueDate,
            ct);

        TempData["SuccessMessage"] = "تمت إحالة المعاملة وتحديث مسارها.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/SubmitForApproval
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitForApproval(
        int correspondenceId,
        string? notes,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        await _correspondenceService.SubmitForApprovalAsync(correspondenceId, currentEmpCode, notes, ct);

        TempData["SuccessMessage"] = "تم رفع المعاملة للاعتماد النهائي.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/ApproveAndDispatch
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAndDispatch(
        int correspondenceId,
        string dispatchMethod,
        CancellationToken ct = default)
    {
        var approverEmpCode = GetCurrentEmployeeCode();
        await _correspondenceService.ApproveAndDispatchExternalAsync(
            correspondenceId,
            approverEmpCode,
            string.IsNullOrWhiteSpace(dispatchMethod) ? "Diplomatic Pouch" : dispatchMethod.Trim(),
            ct);

        TempData["SuccessMessage"] = "تم اعتماد المعاملة وإصدار الرقم الرسمي للتصدير.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/CloseCorrespondence
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseCorrespondence(
        int correspondenceId,
        string? reason,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        await _correspondenceService.CloseCorrespondenceAsync(correspondenceId, currentEmpCode, reason, ct);

        TempData["SuccessMessage"] = "تم إغلاق وحفظ المعاملة في السجل.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/UploadAttachments
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadAttachments(
        int correspondenceId,
        List<IFormFile> files,
        string? description,
        CancellationToken ct = default)
    {
        if (files == null || files.Count == 0)
        {
            TempData["ErrorMessage"] = "يرجى اختيار ملف واحد على الأقل للرفع.";
            return RedirectToAction(nameof(Details), new { id = correspondenceId });
        }

        var currentEmpCode = GetCurrentEmployeeCode();
        await _correspondenceService.AddAttachmentsAsync(
            correspondenceId,
            files,
            description,
            currentEmpCode,
            GetStorageRootPath(),
            ct);

        TempData["SuccessMessage"] = "تم إرفاق الوثائق بنجاح.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // GET: /Correspondence/DownloadAttachment/10
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken ct = default)
    {
        var att = await _db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (att == null || string.IsNullOrWhiteSpace(att.StoragePath))
            return NotFound();

        var fullPath = Path.IsPathRooted(att.StoragePath)
            ? att.StoragePath
            : Path.Combine(_env.ContentRootPath, att.StoragePath);

        if (!System.IO.File.Exists(fullPath))
            return NotFound();

        var contentType = string.IsNullOrWhiteSpace(att.ContentType)
            ? "application/octet-stream"
            : att.ContentType;

        var downloadName = string.IsNullOrWhiteSpace(att.OriginalFileName)
            ? Path.GetFileName(fullPath)
            : att.OriginalFileName;

        return PhysicalFile(fullPath, contentType, downloadName);
    }



    private static int[] ParseIntCsv(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return Array.Empty<int>();

        return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, out var n) ? (int?)n : null)
            .Where(n => n.HasValue)
            .Select(n => n!.Value)
            .ToArray();
    }

    private string GetStorageRootPath() =>
        Path.Combine(_env.ContentRootPath, "App_Data", "CorrespondenceFiles");

    private async Task PopulateOrganizationsAsync(CancellationToken ct)
    {
        ViewBag.Organizations = await _db.ExternalOrganizations
            .AsNoTracking()
            .Where(o => o.IsActive)
            .OrderBy(o => o.NameAr)
            .ToListAsync(ct);
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User?.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) ? empCode : 1001;
    }
}