using System.Data;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using System.Security.Cryptography;
namespace Web.Controllers;

public sealed record EmployeesDropdownItem(int EmpCode, string FullNameAr, int? DepartmentId);
public sealed record DepartmentsDropdownItem(int DeptId, string DeptName);

public class CorrespondencesssController : Controller
{
    private readonly string _aradoConnectionString;
    private readonly CorrespondenceDbContext _db;
    private readonly ICorrespondenceService _correspondenceService;
    private readonly IWebHostEnvironment _env;

    public CorrespondencesssController(
        IConfiguration configuration,
        CorrespondenceDbContext db,
        ICorrespondenceService correspondenceService,
        IWebHostEnvironment env)
    {
        _aradoConnectionString = configuration.GetConnectionString("aradositeConnection")
            ?? configuration["aradositeConnection"]
            ?? throw new InvalidOperationException("Connection string 'aradositeConnection' was not found.");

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
        int page = 1,
    int pageSize = 20,
        CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 5 ? 20 : Math.Min(pageSize, 100);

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
        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages)
            page = totalPages;

        var items = await query
           .OrderByDescending(c => c.Priority)
        .ThenByDescending(c => c.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        await PopulateOrganizationsAsync(ct);
        ViewBag.Direction = direction;
        ViewBag.Status = status;
        ViewBag.Classification = classification;
        ViewBag.Priority = priority;
        ViewBag.OrganizationId = organizationId;
        ViewBag.Search = search;

        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalCount = totalCount;
        ViewBag.TotalPages = totalPages;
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
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        return View(item);
    }

   
    
    [Authorize(Roles = AppRoles.Registrar + "," + AppRoles.Admin)]
    // GET: /Correspondence/CreateIncoming
    public async Task<IActionResult> CreateIncoming(CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
  

        return View(new Correspondence
        {
            Direction = CorrespondenceDirection.Incoming,
            DocumentType = DiplomaticDocumentType.NoteVerbale,
            Classification = SecurityClassification.Restricted,
            Priority = PriorityLevel.Normal,
            Language = "ar"
        });
    }

    [Authorize(Roles = AppRoles.Registrar + "," + AppRoles.Admin)]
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
            await PopulateDepartmentsAsync(ct);
            await PopulateEmployeesAsync(ct);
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



    [Authorize(Roles = AppRoles.Registrar + "," + AppRoles.Admin)]
    // GET: /Correspondence/CreateOutgoingDraft
    public async Task<IActionResult> CreateOutgoingDraft(int? replyToId = null, CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        Correspondence? parent = null;
        if (replyToId.HasValue)
        {
            parent = await _db.Correspondences
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == replyToId.Value, ct);
        }
        var currentEmpCode = GetCurrentEmployeeCode();
        var empCodeRaw = GetCurrentEmployeeCode();
      int currentEmpId = GetCurrentEmployeeCode();
        return View(new Correspondence
        {
            Direction = CorrespondenceDirection.Outgoing,
            DocumentType = DiplomaticDocumentType.NoteVerbale,
            Classification = parent?.Classification ?? SecurityClassification.Restricted,
            Priority = parent?.Priority ?? PriorityLevel.Normal,
            ExternalOrganizationId = parent?.ExternalOrganizationId,
            ParentCorrespondenceId = parent?.Id,
            SubjectAr = parent != null ? $"ردًا على ({parent.ReferenceNumber}): {parent.SubjectAr}" : string.Empty,
            Language = parent?.Language ?? "ar",
           // OriginDepartmentId = parent?.OriginDepartmentId ?? parent?.CurrentDepartmentId,
           CurrentDepartmentId = parent?.CurrentDepartmentId ?? parent?.OriginDepartmentId,
           // CurrentAssignedEmpCode = currentEmpId
        });
    }

    [Authorize(Roles = AppRoles.Registrar + "," + AppRoles.Admin)]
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
        ModelState.Remove(nameof(Correspondence.ReferenceNumber));
        if (!ModelState.IsValid)
        {
            await PopulateOrganizationsAsync(ct);
            return View(model);
        }

        var currentEmpCode = GetCurrentEmployeeCode();

        if (!model.CurrentAssignedEmpCode.HasValue && int.TryParse(currentEmpCode.ToString()?.ToString(), out var empId))
        {
            model.CurrentAssignedEmpCode = empId;
        }

        if (!model.CurrentDepartmentId.HasValue && model.OriginDepartmentId.HasValue)
        {
            model.CurrentDepartmentId = model.OriginDepartmentId;
        }
        else if (!model.OriginDepartmentId.HasValue && model.CurrentDepartmentId.HasValue)
        {
            model.OriginDepartmentId = model.CurrentDepartmentId;
        }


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
    public async Task<IActionResult> CreateInternalMemo(int? parentId = null, bool isCircular = false, CancellationToken ct = default)
    {
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);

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
        {
            await PopulateDepartmentsAsync(ct);
            await PopulateEmployeesAsync(ct);
            return View(model);
        }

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
    // POST: /Correspondence/ApproveAndDispatch
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAndDispatch(
        int correspondenceId,
        string dispatchMethod,
        string? signatureDataUrl,
        CancellationToken ct = default)
    {
        var approverEmpCode = GetCurrentEmployeeCode();
        await EnsureCanApproveAsync(correspondenceId, approverEmpCode, ct);

        if (!string.IsNullOrWhiteSpace(signatureDataUrl))
        {
            var saved = await SaveSignatureAttachmentAsync(correspondenceId, signatureDataUrl, ct);
            if (!saved)
            {
                TempData["ErrorMessage"] = "تعذر حفظ التوقيع الإلكتروني؛ يرجى المحاولة مرة أخرى.";
                return RedirectToAction(nameof(Details), new { id = correspondenceId });
            }
        }

        await _correspondenceService.ApproveAndDispatchExternalAsync(
            correspondenceId,
            approverEmpCode,
            string.IsNullOrWhiteSpace(dispatchMethod) ? "Diplomatic Pouch" : dispatchMethod.Trim(),
            ct);

        TempData["SuccessMessage"] = "تم اعتماد المعاملة وإصدار الرقم الرسمي.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/Reject
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(
        int correspondenceId,
        string reason,
        CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();
        await EnsureCanApproveAsync(correspondenceId, empCode, ct);

        await _correspondenceService.RejectAsync(correspondenceId, empCode, reason, ct);

        TempData["SuccessMessage"] = "تم رفض المعاملة وإعادتها لمنشئها.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // Directors and Admins can approve; anyone else only through an active delegation.
    private async Task EnsureCanApproveAsync(int correspondenceId, int empCode, CancellationToken ct)
    {
        if (User.IsInRole(AppRoles.Director) || User.IsInRole(AppRoles.Admin))
            return;

        var classification = await _db.Correspondences
            .AsNoTracking()
            .Where(c => c.Id == correspondenceId)
            .Select(c => (SecurityClassification?)c.Classification)
            .FirstOrDefaultAsync(ct);

        if (classification == null)
            throw new BusinessRuleException("المعاملة غير موجودة.");

        if (await _correspondenceService.CanApproveByDelegationAsync(empCode, classification.Value, ct))
            return;

        throw new BusinessRuleException("ليست لديك صلاحية الاعتماد أو الرفض.");
    }

    [HttpGet]
    public async Task<IActionResult> ScanLookupoldd(string? token, string? referenceNumber, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token) && string.IsNullOrWhiteSpace(referenceNumber))
            return BadRequest(new { message = "Token or reference number is required." });

        var query = _db.Correspondences.AsNoTracking().AsQueryable();

        var correspondence = !string.IsNullOrWhiteSpace(token)
            ? await query.FirstOrDefaultAsync(c => c.VerificationQrToken == token.Trim(), ct)
            : await query.FirstOrDefaultAsync(c => c.ReferenceNumber == referenceNumber!.Trim(), ct);

        if (correspondence == null)
            return NotFound(new { message = "Matching correspondence not found." });

        _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = correspondence.CurrentAssignedEmpCode ?? 1001,
            Action = "QrScanned",
            Details = $"Verified via QR scan ({correspondence.ReferenceNumber})",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);

        //return Json(new
        //{
        //    correspondence.Id,
        //    correspondence.ReferenceNumber,
        //    correspondence.SubjectAr,
        //    correspondence.SubjectEn,
        //    Status = correspondence.Status.ToString(),
        //    DetailsUrl = Url.Action(nameof(Details), new { id = correspondence.Id })
        //});



        return Json(new
        {
            found = true,
            id = correspondence.Id,
            referenceNumber = correspondence.ReferenceNumber,
            subject = correspondence.SubjectAr ?? correspondence.SubjectEn ?? string.Empty,
            status = correspondence.Status.ToString(),
            detailsUrl = Url.Action(nameof(Details), new { id = correspondence.Id })
        });
    }

    [HttpGet]
    public async Task<IActionResult> ScanLookup(
        string? code,
        string? token,
        string? referenceNumber,
        string? scope,
        CancellationToken ct = default)
    {
        var raw = (code ?? referenceNumber ?? token)?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return Json(new { found = false, message = "Code is required." });

        // استخراج CODE لو كان النص بصيغة TYPE:...|CODE:...|DT:...
        var extractedCode = raw;
        var match = System.Text.RegularExpressions.Regex.Match(
            raw,
            @"CODE:([^|]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
        {
            extractedCode = match.Groups[1].Value.Trim();
        }

        var query = _db.Correspondences.AsNoTracking().AsQueryable();

        // فلترة حسب الاتجاه لو تم تمرير scope
        if (!string.IsNullOrWhiteSpace(scope))
        {
            if (Enum.TryParse<CorrespondenceDirection>(scope, ignoreCase: true, out var parsedDirection))
            {
                query = query.Where(c => c.Direction == parsedDirection);
            }
            else if (string.Equals(scope, "Internal", StringComparison.OrdinalIgnoreCase))
            {
                // لو الداخلية لها قيمة مختلفة في CorrespondenceDirection عدّليها هنا
                query = query.Where(c => c.Direction.ToString().Contains("Internal", StringComparison.OrdinalIgnoreCase));
            }
        }

        var correspondence = await query.FirstOrDefaultAsync(c =>
            c.ReferenceNumber == extractedCode ||
            (!string.IsNullOrWhiteSpace(token) && c.VerificationQrToken == token.Trim()) ||
            c.VerificationQrToken == raw ||
            c.ExternalReferenceNumber == extractedCode, ct);

        if (correspondence == null)
            return Json(new { found = false, code = extractedCode });

        var actorEmpCode = correspondence.CurrentAssignedEmpCode ?? correspondence.CreatedByEmpCode;
        var empClaim = User?.FindFirst("EmpCode")?.Value;
        if (int.TryParse(empClaim, out var parsedEmpCode))
            actorEmpCode = parsedEmpCode;

        _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = actorEmpCode,
            Action = "BarcodeOrQrScanned",
            Details = $"Scanned ({scope ?? correspondence.Direction.ToString()}): {correspondence.ReferenceNumber}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);

        return Json(new
        {
            found = true,
            id = correspondence.Id,
            referenceNumber = correspondence.ReferenceNumber,
            externalReferenceNumber = correspondence.ExternalReferenceNumber,
            direction = correspondence.Direction.ToString(),
            subject = correspondence.SubjectAr ?? correspondence.SubjectEn ?? correspondence.SubjectFr ?? string.Empty,
            status = correspondence.Status.ToString(),
            detailsUrl = Url.Action(nameof(Details), new { id = correspondence.Id })
        });
    }

    [HttpPost]
    public async Task<IActionResult> ConfirmReceipt(int id, CancellationToken ct = default)
    {
        var correspondence = await _db.Correspondences.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (correspondence == null)
            return Json(new { success = false, message = "Correspondence not found." });

        var actorEmpCode = correspondence.CurrentAssignedEmpCode ?? correspondence.CreatedByEmpCode;
        var empClaim = User?.FindFirst("EmpCode")?.Value;
        if (int.TryParse(empClaim, out var parsedEmpCode))
        {
            actorEmpCode = parsedEmpCode;
            correspondence.CurrentAssignedEmpCode = parsedEmpCode;
        }

        // نقل المعاملة إلى InProgress فقط إذا كانت في حالة Registered أو Dispatched
        if (correspondence.Status == CorrespondenceStatus.Registered ||
            correspondence.Status == CorrespondenceStatus.Dispatched)
        {
            correspondence.Status = CorrespondenceStatus.InProgress;
        }

        _db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = actorEmpCode,
            Action = "ReceiptConfirmed",
            Details = $"Receipt confirmed via scan ({correspondence.ReferenceNumber}) - Status: {correspondence.Status}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);

        return Json(new
        {
            success = true,
            status = correspondence.Status.ToString()
        });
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

        var root = Path.GetFullPath(GetStorageRootPath());
        var fullPath = Path.IsPathRooted(att.StoragePath)
            ? Path.GetFullPath(att.StoragePath)
            : Path.GetFullPath(Path.Combine(root, att.StoragePath));

        // never serve anything outside the attachments folder
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return NotFound();

        if (!System.IO.File.Exists(fullPath))
            return NotFound();

        // integrity check: the file must still match the hash saved at upload time
        await using (var fs = System.IO.File.OpenRead(fullPath))
        {
            var hash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(fs, ct));
            if (!string.Equals(hash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status409Conflict, "تم اكتشاف تعديل على الملف بعد رفعه. لا يمكن تنزيله.");
        }

        var contentType = string.IsNullOrWhiteSpace(att.ContentType) ? "application/octet-stream" : att.ContentType;
        var downloadName = string.IsNullOrWhiteSpace(att.OriginalFileName) ? Path.GetFileName(fullPath) : att.OriginalFileName;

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

    private async Task PopulateDepartmentsAsync(CancellationToken ct)
    {
        var departments = new List<DepartmentDropdownItem>();

        const string sql = """
            SELECT
                DeptID,
                DeptNameConf
            FROM dbo.IntranetDepts
            WHERE LTRIM(RTRIM(ISNULL(Active, ''))) IN ('Y', '1', 'True', 'true')
            ORDER BY DeptNameConf;
            """;

        await using var conn = new SqlConnection(_aradoConnectionString);
        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 30
        };

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        int deptIdOrd = reader.GetOrdinal("DeptID");
        int deptNameOrd = reader.GetOrdinal("DeptNameConf");
        while (await reader.ReadAsync(ct))
        {
            int deptId = Convert.ToInt32(reader.GetValue(deptIdOrd));
            string deptName = reader.IsDBNull(deptNameOrd)
                ? string.Empty
                : reader.GetString(deptNameOrd).Trim();

            if (!string.IsNullOrWhiteSpace(deptName))
            {
                departments.Add(new DepartmentDropdownItem(deptId, deptName));
            }
        }

        ViewBag.Departments = departments
                .GroupBy(d => d.DeptId) // أو غيّريها إلى d.DeptName.ToLowerInvariant() لو الاسم مكرر بـ ID مختلف
                .Select(g => g.First())
                .OrderBy(d => d.DeptName)
                .ToList();
    }




    private async Task PopulateEmployeesAsync(CancellationToken ct)
    {
        var employees = new List<EmployeeDropdownItem>();

        const string sql = """
            SELECT
                EMPCODE,
                FULLNAME,
                DeptID
            FROM dbo.IntranetEmployees
            WHERE LTRIM(RTRIM(ISNULL(Active, ''))) IN ('Y', '1')
            ORDER BY FULLNAME;
            """;

        await using var conn = new SqlConnection(_aradoConnectionString);
        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 30
        };

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        int empCodeOrd = reader.GetOrdinal("EMPCODE");
        int fullNameOrd = reader.GetOrdinal("FULLNAME");
        int deptIdOrd = reader.GetOrdinal("DeptID");

        while (await reader.ReadAsync(ct))
        {
            int empCode = Convert.ToInt32(reader.GetValue(empCodeOrd));
            string fullName = reader.IsDBNull(fullNameOrd)
                ? string.Empty
                : reader.GetString(fullNameOrd).Trim();
            int? deptId = reader.IsDBNull(deptIdOrd)
                ? null
                : Convert.ToInt32(reader.GetValue(deptIdOrd));

            employees.Add(new EmployeeDropdownItem(empCode, fullName, deptId));
        }

        ViewBag.Employees = employees;
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode)
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }





    // Action مستقل لحفظ التوقيع الإلكتروني كملف PNG مرفق بالمعاملة
    // Action مستقل لحفظ التوقيع الإلكتروني كملف PNG مرفق بالمعاملة
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSignature(int correspondenceId, string? signatureDataUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(signatureDataUrl))
            return BadRequest(new { message = "يرجى التوقيع أولاً قبل الحفظ." });

        try
        {
            var saved = await SaveSignatureAttachmentAsync(correspondenceId, signatureDataUrl, ct);
            if (!saved)
                return BadRequest(new { message = "بيانات التوقيع غير صالحة." });

            return Ok(new { message = "تم حفظ التوقيع الإلكتروني وإرفاقه بالمعاملة بنجاح." });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "حدث خطأ أثناء حفظ التوقيع: " + ex.Message });
        }
    }

    private async Task<bool> SaveSignatureAttachmentAsync(int correspondenceId, string signatureDataUrl, CancellationToken ct)
    {
        const string prefix = "data:image/png;base64,";
        if (!signatureDataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var base64 = signatureDataUrl[prefix.Length..];
        byte[] imageBytes;
        try
        {
            imageBytes = Convert.FromBase64String(base64);
        }
        catch
        {
            return false;
        }

        var signaturesFolder = Path.Combine(GetStorageRootPath(), "Signatures");
        Directory.CreateDirectory(signaturesFolder);

        var fileName = $"sig-{correspondenceId}-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
        var fullPath = Path.Combine(signaturesFolder, fileName);
        await System.IO.File.WriteAllBytesAsync(fullPath, imageBytes, ct);

        var sha256Hex = Convert.ToHexString(SHA256.HashData(imageBytes));
        var empCode = GetCurrentEmployeeCode();

        var attachment = new CorrespondenceAttachment
        {
            CorrespondenceId = correspondenceId,
            Description = "Electronic Signature",
            OriginalFileName = fileName,
            StoragePath = Path.Combine("Signatures", fileName),
            ContentType = "image/png",
            FileSizeBytes = imageBytes.LongLength,
            AttachmentRole = "ElectronicSignature",
            Language = "ar",
            Version = 1,
            Sha256Hash = sha256Hex,
            UploadedByEmpCode = empCode,
            UploadedAt = DateTime.UtcNow
        };

        _db.Set<CorrespondenceAttachment>().Add(attachment);
        await _db.SaveChangesAsync(ct);
        return true;
    }



    // GET: /Correspondence/PreviewAttachment/10
    [HttpGet]
    public async Task<IActionResult> PreviewAttachment(int id, CancellationToken ct = default)
    {
        var att = await _db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (att == null || string.IsNullOrWhiteSpace(att.StoragePath))
            return NotFound();

        var root = Path.GetFullPath(GetStorageRootPath());
        var fullPath = Path.IsPathRooted(att.StoragePath)
            ? Path.GetFullPath(att.StoragePath)
            : Path.GetFullPath(Path.Combine(root, att.StoragePath));

        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return NotFound();

        if (!System.IO.File.Exists(fullPath))
            return NotFound();

        await using (var fs = System.IO.File.OpenRead(fullPath))
        {
            var hash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(fs, ct));
            if (!string.Equals(hash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status409Conflict, "تم اكتشاف تعديل على الملف بعد رفعه.");
        }

        var contentType = string.IsNullOrWhiteSpace(att.ContentType) ? "image/png" : att.ContentType;
        return PhysicalFile(fullPath, contentType);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSignedDocument(
    int correspondenceId,
    int? sourceAttachmentId,
    string? signedDocumentDataUrl,
    CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(signedDocumentDataUrl))
            return BadRequest(new { message = "بيانات المستند الموقّع غير موجودة." });

        const string prefix = "data:image/png;base64,";
        if (!signedDocumentDataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "صيغة المستند الموقّع غير مدعومة." });

        byte[] imageBytes;
        try
        {
            imageBytes = Convert.FromBase64String(signedDocumentDataUrl[prefix.Length..]);
        }
        catch
        {
            return BadRequest(new { message = "تعذر فك ترميز الصورة الموقّعة." });
        }

        var signedFolder = Path.Combine(GetStorageRootPath(), "SignedDocuments");
        Directory.CreateDirectory(signedFolder);

        var fileName = $"signed-doc-{correspondenceId}-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
        var fullPath = Path.Combine(signedFolder, fileName);
        await System.IO.File.WriteAllBytesAsync(fullPath, imageBytes, ct);

        var sha256Hex = Convert.ToHexString(SHA256.HashData(imageBytes));
        var empCode = GetCurrentEmployeeCode();

        var nextVersion = 1;
        if (sourceAttachmentId.HasValue)
        {
            var maxVer = await _db.Set<CorrespondenceAttachment>()
                .Where(a => a.CorrespondenceId == correspondenceId)
                .Select(a => (int?)a.Version)
                .MaxAsync(ct) ?? 1;
            nextVersion = maxVer + 1;
        }

        var attachment = new CorrespondenceAttachment
        {
            CorrespondenceId = correspondenceId,
            Description = sourceAttachmentId.HasValue
                ? $"Signed Document (from Attachment #{sourceAttachmentId.Value})"
                : "Signed Document Before Routing",
            OriginalFileName = fileName,
            StoragePath = Path.Combine("SignedDocuments", fileName),
            ContentType = "image/png",
            FileSizeBytes = imageBytes.LongLength,
            AttachmentRole = "SignedDocument",
            Language = "ar",
            Version = nextVersion,
            Sha256Hash = sha256Hex,
            UploadedByEmpCode = empCode,
            UploadedAt = DateTime.UtcNow
        };

        _db.Set<CorrespondenceAttachment>().Add(attachment);
        await _db.SaveChangesAsync(ct);

        return Ok(new { message = "تم حفظ المستند الموقّع بنجاح؛ يمكنكِ الآن إتمام التحويل." });
    }


}