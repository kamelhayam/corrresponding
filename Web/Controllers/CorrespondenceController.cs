using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using Web.Data;
using Web.Security;
namespace Web.Controllers;

public sealed record EmployeeDropdownItem(int EmpCode, string FullNameAr, int? DepartmentId);
public sealed record DepartmentDropdownItem(int DeptId, string DeptName);

[Authorize]
public class CorrespondenceController(
    CorrespondenceDbContext db,
    ICorrespondenceService correspondenceService,
    IOrganizationDirectoryService directoryService,
    IDocumentManagementConnector dmsConnector,
    IWebHostEnvironment env,
    ILogger<CorrespondenceController> logger) : Controller
{

    static string ComputeSha256Hex(byte[] data)
    {
        var hash = SHA256.HashData(data);
        return Convert.ToHexString(hash); // Uppercase Hex
    }
    // GET: /Correspondence
    [RequireFunction(CorrespondenceFunctions.Index)]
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

        var query = db.Correspondences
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
                .ThenByDescending(c => c.Id)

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
    [RequireFunction(CorrespondenceFunctions.MyInbox)]
    public async Task<IActionResult> MyInbox(CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();

        var assignedItems = await db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.CurrentAssignedEmpCode == empCode && c.Status != CorrespondenceStatus.Closed)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.DueDate ?? DateTime.MaxValue)
            .ToListAsync(ct);

        var pendingApprovalItems = await db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.Status == CorrespondenceStatus.PendingApproval)
            .OrderByDescending(c => c.Priority)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

        var overdueItems = await db.Correspondences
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
    [RequireFunction(CorrespondenceFunctions.Details)]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {

        var item = await db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Include(c => c.Actions)
            .Include(c => c.Recipients)

                .ThenInclude(r => r.ExternalOrganization)
            .FirstOrDefaultAsync(c => c.Id == id, ct);




        if (item == null)
            return NotFound();

        var attachments = await db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .OrderByDescending(a => a.UploadedAt)
            .ToListAsync(ct);

        var auditLogs = await db.CorrespondenceAuditLogs
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(ct);

        var linkedItems = await db.Correspondences
            .AsNoTracking()
            .Where(c => c.ParentCorrespondenceId == id || (item.ParentCorrespondenceId.HasValue && c.Id == item.ParentCorrespondenceId.Value))
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        ViewBag.Attachments = attachments;
        ViewBag.AttachmentsSummary = attachments.Count > 0
            ? attachments.Count.ToString()
            : "بدون";

       // var canViewContent = CanViewCorrespondenceContent(item);
        var canViewContent = await CanViewCorrespondenceContentAsync(item, ct);
        var canActOnCorrespondence = await CanActOnCorrespondenceAsync(item, ct);
        var isCcReadOnly = canViewContent && !canActOnCorrespondence && await IsCcRecipientAsync(item, ct);
        var currentEmpCode = GetCurrentEmployeeCode();
        var currentDeptId = await GetCurrentDepartmentIdAsync(ct);

        var ccRecipient = canViewContent
            ? item.Recipients?.FirstOrDefault(r => r.IsCopyTo &&
                ((currentEmpCode > 0 && r.InternalEmpCode == currentEmpCode) ||
                 (currentDeptId.HasValue && r.InternalDepartmentId == currentDeptId.Value)))
            : null;

        ViewBag.CcRecipientId = ccRecipient?.Id;
        ViewBag.CcIsAcknowledged = ccRecipient?.IsAcknowledged ?? false;
        ViewBag.CcAcknowledgedAt = ccRecipient?.AcknowledgedAt;
        ViewBag.CanViewContent = canViewContent;
        ViewBag.CanActOnCorrespondence = canActOnCorrespondence;
        ViewBag.IsReadOnlyCc = isCcReadOnly;

        ViewBag.AuditLogs = auditLogs;
        ViewBag.LinkedItems = linkedItems;
        ViewBag.LatestAiInsight = await db.CorrespondenceAiInsights
            .AsNoTracking()
            .Where(x => x.CorrespondenceId == id)
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        var departmentsList = ViewBag.Departments as IEnumerable<DepartmentDropdownItem>
    ?? Enumerable.Empty<DepartmentDropdownItem>();
        var employeesList = ViewBag.Employees as IEnumerable<EmployeeDropdownItem>
            ?? Enumerable.Empty<EmployeeDropdownItem>();

        var currentDeptName = item.CurrentDepartmentId.HasValue
            ? departmentsList.FirstOrDefault(d => d.DeptId == item.CurrentDepartmentId.Value)?.DeptName
            : null;

        var currentEmpName = item.CurrentAssignedEmpCode.HasValue
            ? employeesList.FirstOrDefault(e => e.EmpCode == item.CurrentAssignedEmpCode.Value)?.FullNameAr
            : null;



        var originDeptName = item.OriginDepartmentId.HasValue
    ? departmentsList.FirstOrDefault(d => d.DeptId == item.OriginDepartmentId.Value)?.DeptName
    : null;

        ViewBag.OriginDepartmentName = originDeptName;

        ViewBag.CurrentDepartmentName = currentDeptName;
        ViewBag.CurrentEmployeeName = currentEmpName;


        DocumentTemplate? selectedTemplate = null;
        if (item.DocumentTemplateId.HasValue)
        {
            selectedTemplate = await db.DocumentTemplates
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == item.DocumentTemplateId.Value, ct);
        }

        var latestSignature = attachments
            .Where(a => string.Equals(a.AttachmentRole, "ElectronicSignature", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.UploadedAt)
            .FirstOrDefault();

        ViewBag.SelectedTemplate = selectedTemplate;
        ViewBag.StampText = !string.IsNullOrWhiteSpace(item.StampText)
            ? item.StampText
            : selectedTemplate?.StampLabel;
        ViewBag.StampColorHex = selectedTemplate?.StampColorHex ?? "#155b4b";
        ViewBag.LatestSignatureAttachmentId = latestSignature?.Id;
        if (!canViewContent)
        {
            item.BodyHtml = null;
            item.Summary = null;
            attachments = new List<CorrespondenceAttachment>();
            ViewBag.Attachments = attachments;
            ViewBag.AttachmentsSummary = "مقيد";
            ViewBag.SelectedTemplate = null;
            ViewBag.LatestSignatureAttachmentId = null;

            ViewBag.IsReadOnlyCc = false;
            ViewBag.CanActOnCorrespondence = false;
            ViewBag.CcRecipientId = null;
            ViewBag.CcIsAcknowledged = false;
            ViewBag.CcAcknowledgedAt = null;
        }
        return View(item);
    }



    // GET: /Correspondence/CreateIncoming
    [RequireFunction(CorrespondenceFunctions.CreateIncoming)]
    public async Task<IActionResult> CreateIncoming(CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        await PopulateDocumentTemplatesAsync("Incoming", ct);
        return View(new Correspondence
        {
            Direction = CorrespondenceDirection.Incoming,
            DocumentType = DiplomaticDocumentType.NoteVerbale,
            Classification = SecurityClassification.Restricted,
            Priority = PriorityLevel.Normal,
            Language = "ar"
        });
    }


    private static string? NormalizeStampText(string? stampText, int maxLength = 80)
    {
        if (string.IsNullOrWhiteSpace(stampText))
            return null;

        var trimmed = stampText.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    // POST: /Correspondence/CreateIncoming
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.CreateIncoming)]
    public async Task<IActionResult> CreateIncoming(
        Correspondence model,
        int targetDepartmentId,
        int? targetEmpCode,
        string? initialInstructions,
        int? documentTemplateId,
        string? stampText,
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
            await PopulateDocumentTemplatesAsync("Incoming", ct);
            return View(model);
        }
        if (documentTemplateId.HasValue)
            model.DocumentTemplateId = documentTemplateId.Value;

        var normalizedStamp = NormalizeStampText(stampText);
        if (!string.IsNullOrWhiteSpace(normalizedStamp))
            model.StampText = normalizedStamp;


        var currentEmpCode = GetCurrentEmployeeCode();
        var created = await correspondenceService.RegisterIncomingExternalAsync(
            model,
            targetDepartmentId,
            targetEmpCode,
            initialInstructions,
            currentEmpCode,
            ct);

        if (files is { Count: > 0 })
        {
            await correspondenceService.AddAttachmentsAsync(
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
    [RequireFunction(CorrespondenceFunctions.CreateOutgoingDraft)]
    public async Task<IActionResult> CreateOutgoingDraft(int? replyToId = null, CancellationToken ct = default)
    {
        await PopulateOrganizationsAsync(ct);
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        await PopulateDocumentTemplatesAsync("Outgoing", ct);
        
        
        Correspondence? parent = null;
        if (replyToId.HasValue)
        {
            parent = await db.Correspondences
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == replyToId.Value, ct);
        }

        var currentEmpId = GetCurrentEmployeeCode();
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
            CurrentDepartmentId = parent?.CurrentDepartmentId ?? parent?.OriginDepartmentId,
            CurrentAssignedEmpCode = currentEmpId
        });
    }

    // POST: /Correspondence/CreateOutgoingDraft
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.CreateOutgoingDraft)]
    public async Task<IActionResult> CreateOutgoingDraft(
        Correspondence model,
        int[]? copyToOrgIds,
        List<IFormFile>? files,
        int? documentTemplateId,
        string? stampText,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        ModelState.Remove(nameof(Correspondence.ReferenceNumber));
        if (!ModelState.IsValid)
        {
            await PopulateOrganizationsAsync(ct);
            await PopulateDepartmentsAsync(ct);
            await PopulateEmployeesAsync(ct);
            await PopulateDocumentTemplatesAsync("Outgoing", ct);

            return View(model);
        }
        if (documentTemplateId.HasValue)
            model.DocumentTemplateId = documentTemplateId.Value;

        var normalizedStamp = NormalizeStampText(stampText);
        if (!string.IsNullOrWhiteSpace(normalizedStamp))
            model.StampText = normalizedStamp;


        var currentEmpCode = GetCurrentEmployeeCode();

        if (!model.CurrentAssignedEmpCode.HasValue)
            model.CurrentAssignedEmpCode = currentEmpCode;

        if (!model.CurrentDepartmentId.HasValue && model.OriginDepartmentId.HasValue)
            model.CurrentDepartmentId = model.OriginDepartmentId;
        else if (!model.OriginDepartmentId.HasValue && model.CurrentDepartmentId.HasValue)
            model.OriginDepartmentId = model.CurrentDepartmentId;

        var created = await correspondenceService.CreateOutgoingDraftAsync(
            model,
            copyToOrgIds ?? Array.Empty<int>(),
            currentEmpCode,
            ct);

        if (files is { Count: > 0 })
        {
            await correspondenceService.AddAttachmentsAsync(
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
    [RequireFunction(CorrespondenceFunctions.CreateInternalMemo)]
    public async Task<IActionResult> CreateInternalMemoollllllll(int? parentId = null, bool isCircular = false, CancellationToken ct = default)
    {
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        await PopulateDocumentTemplatesAsync("Internal", ct);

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


    [RequireFunction(CorrespondenceFunctions.CreateInternalMemo)]
    public async Task<IActionResult> CreateInternalMemo(
    int? id = null,
    bool edit = false,
    int? parentId = null,
    bool isCircular = false,
    CancellationToken ct = default)
    {
        await PopulateDepartmentsAsync(ct);
        await PopulateEmployeesAsync(ct);
        await PopulateDocumentTemplatesAsync("Internal", ct);

        if (id.HasValue && edit)
        {
            var existing = await db.Correspondences
                .Include(c => c.Recipients)
                .FirstOrDefaultAsync(c => c.Id == id.Value, ct);

            if (existing == null)
                return NotFound();

            if (!await CanActOnCorrespondenceAsync(existing, ct))
                return Forbid();

            ViewBag.IsEditMode = true;
            ViewBag.EditingCorrespondenceId = existing.Id;
            ViewBag.ExistingAttachments = await db.Set<CorrespondenceAttachment>()
                .AsNoTracking()
                .Where(a => a.CorrespondenceId == existing.Id)
                .OrderByDescending(a => a.UploadedAt)
                .ToListAsync(ct);

            return View(existing);
        }


      

        ViewBag.IsEditMode = false;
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
    [RequireFunction(CorrespondenceFunctions.CreateInternalMemo)]
    public async Task<IActionResult> CreateInternalMemooooold(
        Correspondence model,
        int? editingId,
        string? targetDepartmentIdsCsv,
        string? targetEmpCodesCsv,
        RoutingActionType actionType,
        string? instructions,
        int? documentTemplateId,
        string? stampText,
        bool requiresDirectorApproval,
        List<IFormFile>? files,
        CancellationToken ct = default)
    {
        var targetEditId = editingId is > 0 ? editingId.Value : (model.Id > 0 ? model.Id : 0);
        var isEditMode = targetEditId > 0;




        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        if (!ModelState.IsValid)
        {
            await PopulateDepartmentsAsync(ct);
            await PopulateEmployeesAsync(ct);
            await PopulateDocumentTemplatesAsync("Internal", ct);
            ViewBag.IsEditMode = isEditMode;
            ViewBag.EditingCorrespondenceId = isEditMode ? targetEditId : (int?)null;
            return View(model);
        }
        if (documentTemplateId.HasValue)
            model.DocumentTemplateId = documentTemplateId.Value;

        var normalizedStamp = NormalizeStampText(stampText);
        if (!string.IsNullOrWhiteSpace(normalizedStamp))
            model.StampText = normalizedStamp;

        var deptIds = ParseIntCsv(targetDepartmentIdsCsv);
        var empCodes = ParseIntCsv(targetEmpCodesCsv);
        var currentEmpCode = GetCurrentEmployeeCode();


        if (!model.OriginDepartmentId.HasValue)
        {
            var empDeptId = (ViewBag.Employees as IEnumerable<EmployeeDropdownItem>)?
                .FirstOrDefault(e => e.EmpCode == currentEmpCode)?.DepartmentId;
            model.OriginDepartmentId = empDeptId ?? model.CurrentDepartmentId;
        }
        var created = await correspondenceService.SendInternalMemoAsync(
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
            await correspondenceService.AddAttachmentsAsync(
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





    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.CreateInternalMemo)]
    public async Task<IActionResult> CreateInternalMemo(
    Correspondence model,
    int? editingId,
    string? targetDepartmentIdsCsv,
    string? targetEmpCodesCsv,
    RoutingActionType actionType,
    string? instructions,
    int? documentTemplateId,
    string? stampText,
    bool requiresDirectorApproval,
    List<IFormFile>? files,
    CancellationToken ct = default)
    {
        var targetEditId = editingId is > 0 ? editingId.Value : (model.Id > 0 ? model.Id : 0);
        var isEditMode = targetEditId > 0;

        if (string.IsNullOrWhiteSpace(model.SubjectAr))
            ModelState.AddModelError(nameof(model.SubjectAr), "الموضوع باللغة العربية مطلوب.");

        if (!ModelState.IsValid)
        {
            await PopulateDepartmentsAsync(ct);
            await PopulateEmployeesAsync(ct);
            await PopulateDocumentTemplatesAsync("Internal", ct);
            ViewBag.IsEditMode = isEditMode;
            ViewBag.EditingCorrespondenceId = isEditMode ? targetEditId : (int?)null;
            return View(model);
        }

        var currentEmpCode = GetCurrentEmployeeCode();
        var normalizedStamp = NormalizeStampText(stampText);

        if (isEditMode)
        {
            var existing = await db.Correspondences
                .FirstOrDefaultAsync(c => c.Id == targetEditId, ct);

            if (existing == null)
                return NotFound();

            if (!await CanActOnCorrespondenceAsync(existing, ct))
                return Forbid();

            var oldStatus = existing.Status;

            existing.SubjectAr = model.SubjectAr.Trim();
            existing.SubjectEn = model.SubjectEn?.Trim();
            existing.SubjectFr = model.SubjectFr?.Trim();
            existing.BodyHtml = model.BodyHtml;
            existing.Summary = model.Summary;
            existing.DocumentType = model.DocumentType;
            existing.Classification = model.Classification;
            existing.Priority = model.Priority;
            existing.Language = string.IsNullOrWhiteSpace(model.Language) ? "ar" : model.Language;
            existing.DueDate = model.DueDate;

            if (documentTemplateId.HasValue)
                existing.DocumentTemplateId = documentTemplateId.Value;

            if (!string.IsNullOrWhiteSpace(normalizedStamp))
                existing.StampText = normalizedStamp;

            if (existing.Status == CorrespondenceStatus.Rejected)
                existing.Status = CorrespondenceStatus.InProgress;

            existing.CurrentAssignedEmpCode = currentEmpCode;

            if (files is { Count: > 0 })
            {
                await correspondenceService.AddAttachmentsAsync(
                    existing.Id,
                    files,
                    "مرفقات محدّثة للمذكرة الداخلية",
                    currentEmpCode,
                    GetStorageRootPath(),
                    ct);
            }

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = existing.Id,
                EmpCode = currentEmpCode,
                Action = "InternalMemoUpdated",
                Details = $"Updated internal memo content/metadata (Status: {oldStatus} -> {existing.Status}).",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);

            TempData["SuccessMessage"] = $"تم تحديث المذكرة الداخلية رقم: {existing.ReferenceNumber}";
            return RedirectToAction(nameof(Details), new { id = existing.Id });
        }

        // ضمان عدم تمرير Id قديم لـ EF Core عند الإنشاء الجديد
        model.Id = 0;

        if (documentTemplateId.HasValue)
            model.DocumentTemplateId = documentTemplateId.Value;

        if (!string.IsNullOrWhiteSpace(normalizedStamp))
            model.StampText = normalizedStamp;

        var deptIds = ParseIntCsv(targetDepartmentIdsCsv);
        var empCodes = ParseIntCsv(targetEmpCodesCsv);

        if (!model.OriginDepartmentId.HasValue)
        {
            var empDeptId = (ViewBag.Employees as IEnumerable<EmployeeDropdownItem>)?
                .FirstOrDefault(e => e.EmpCode == currentEmpCode)?.DepartmentId;
            model.OriginDepartmentId = empDeptId ?? model.CurrentDepartmentId;
        }

        var created = await correspondenceService.SendInternalMemoAsync(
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
            await correspondenceService.AddAttachmentsAsync(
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





    private async Task<Correspondence?> LoadCorrespondenceForAuthorizationAsync(int id, CancellationToken ct)
    {
        return await db.Correspondences
            .AsNoTracking()
            .Include(c => c.Recipients)
            .FirstOrDefaultAsync(c => c.Id == id, ct);
    }

    // POST: /Correspondence/RouteAction
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.RouteAction)]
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

        var corr = await LoadCorrespondenceForAuthorizationAsync(correspondenceId, ct);
        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();
        if (!toDeptId.HasValue && !toEmpCode.HasValue)
        {
            TempData["ErrorMessage"] = "يجب اختيار القسم المحال إليه أو الموظف المحال إليه قبل تنفيذ الإحالة.";
            return RedirectToAction(nameof(Details), new { id = correspondenceId });
        }
        await correspondenceService.RouteCorrespondenceAsync(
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
    [RequireFunction(CorrespondenceFunctions.SubmitForApproval)]
    public async Task<IActionResult> SubmitForApproval(
        int correspondenceId,
        string? notes,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        var corr = await LoadCorrespondenceForAuthorizationAsync(correspondenceId, ct);
        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();
        await correspondenceService.SubmitForApprovalAsync(correspondenceId, currentEmpCode, notes, ct);

        TempData["SuccessMessage"] = "تم رفع المعاملة للاعتماد النهائي.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/ApproveAndDispatch
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.ApproveAndDispatch)]
    public async Task<IActionResult> ApproveAndDispatch(
        int correspondenceId,
        string dispatchMethod,
        string? signatureDataUrl,
        CancellationToken ct = default)
    {
   

  
        var corr = await LoadCorrespondenceForAuthorizationAsync(correspondenceId, ct);
        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();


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

        await correspondenceService.ApproveAndDispatchExternalAsync(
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
    [RequireFunction(CorrespondenceFunctions.Reject)]
    public async Task<IActionResult> Rejectold(
        int correspondenceId,
        string reason,
        CancellationToken ct = default)
    {
        var corr = await LoadCorrespondenceForAuthorizationAsync(correspondenceId, ct);
        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "يرجى إدخال سبب رفض المعاملة.";
            return RedirectToAction(nameof(Details), new { id = correspondenceId });
        }

        var empCode = GetCurrentEmployeeCode();
        await EnsureCanApproveAsync(correspondenceId, empCode, ct);

       
        var previousStatus = corr.Status;
        await correspondenceService.RejectAsync(correspondenceId, empCode, reason.Trim(), ct);
      
        var detailsUrl = Url.Action(
            action: nameof(Details),
            controller: "Correspondence",
            values: new { id = correspondenceId },
            protocol: Request.Scheme);

        var editInternalMemoUrl = Url.Action(
            action: nameof(CreateInternalMemo),
            controller: "Correspondence",
            values: new { id = correspondenceId, edit = true }, // أو parentId حسب الـ action عندك
            protocol: Request.Scheme);




    //   

        TempData["SuccessMessage"] = "تم رفض المعاملة وإعادتها لمنشئها.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }





    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.Reject)]
    public async Task<IActionResult> Reject(
        int correspondenceId,
        string reason,
        CancellationToken ct = default)
    {
        var corr = await LoadCorrespondenceForAuthorizationAsync(correspondenceId, ct);
        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();

        var allowedRejectStatuses = new[]
        {
            CorrespondenceStatus.InProgress,
            CorrespondenceStatus.PendingApproval
        };

        if (!allowedRejectStatuses.Contains(corr.Status))
        {
            TempData["ErrorMessage"] = "لا يمكن رفض المعاملة إلا وهي قيد المعالجة أو بانتظار الاعتماد.";
            return RedirectToAction(nameof(Details), new { id = correspondenceId });
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "يرجى إدخال سبب رفض المعاملة.";
            return RedirectToAction(nameof(Details), new { id = correspondenceId });
        }

        var empCode = GetCurrentEmployeeCode();
        await EnsureCanApproveAsync(correspondenceId, empCode, ct);

        var previousStatus = corr.Status;
        var trimmedReason = reason.Trim();

        await correspondenceService.RejectAsync(correspondenceId, empCode, trimmedReason, ct);

        var targetResumeStatus = CorrespondenceStatus.InProgress;
        //previousStatus == CorrespondenceStatus.PendingApproval
        //    ? CorrespondenceStatus.PendingApproval
        //    : CorrespondenceStatus.InProgress;

        var isPendingApproval = previousStatus == CorrespondenceStatus.PendingApproval;
        


        var config = HttpContext.RequestServices.GetService<IConfiguration>();

        var expiresAtUnix = DateTimeOffset.UtcNow.AddDays(7).ToUnixTimeSeconds();
        var signingKey = config?["EmailActionSigningKey"] ?? "CHANGE_ME_IN_SECRETS";
        var payload = $"{correspondenceId}:{(int)targetResumeStatus}:{expiresAtUnix}";
        var token = SignResumeToken(payload, signingKey);

        var resumeUrl = Url.Action(
            action: nameof(ConfirmResumeFromRejection),
            controller: "Correspondence",
            values: new
            {
                id = correspondenceId,
                targetStatus = targetResumeStatus,
                exp = expiresAtUnix,
                token,
                goToEditMemo = !isPendingApproval
            },
            protocol: Request.Scheme) ?? string.Empty;

        var detailsUrl = Url.Action(
            action: nameof(Details),
            controller: "Correspondence",
            values: new { id = correspondenceId },
            protocol: Request.Scheme);

        var primaryUrl = resumeUrl;
        var primaryText = isPendingApproval
            ? "إعادة إلى بانتظار الاعتماد وفتح المعاملة"
            : "إعادة إلى قيد المعالجة وتعديل المذكرة";

        var secondaryUrl = detailsUrl;
        var secondaryText = "عرض تفاصيل المعاملة";

        var referenceNumber = string.IsNullOrWhiteSpace(corr.ReferenceNumber)
            ? $"#{corr.Id}"
            : corr.ReferenceNumber;

        var subjectText = corr.SubjectAr ?? corr.SubjectEn ?? corr.SubjectFr ?? referenceNumber;
        var rejectedByName = User.Identity?.Name ?? $"موظف #{empCode}";

        var recipientEmpCode = corr.CreatedByEmpCode;
        var recipientName = $"موظف #{recipientEmpCode}";
        string? recipientEmail = null;

        if (recipientEmpCode > 0)
        {
            var empDetails = await directoryService.GetEmployeedetailsbyCodeAsync(recipientEmpCode, ct);
            if (empDetails != null)
            {
                recipientEmail = empDetails.Email;
                if (!string.IsNullOrWhiteSpace(empDetails.FullNameAr))
                    recipientName = empDetails.FullNameAr;
            }

            if (string.IsNullOrWhiteSpace(recipientEmail) && config != null)
            {
                var fallbackEmail = config[$"EmployeeEmails:{recipientEmpCode}"];
                if (!string.IsNullOrWhiteSpace(fallbackEmail))
                    recipientEmail = fallbackEmail;
            }
        }

        logger.LogInformation(
            "Attempting rejection email for CorrId={Id}, To={Email}, Host={Host}, Port={Port}",
            correspondenceId,
            recipientEmail,
            config?["Smtp:Host"],
            config?["Smtp:Port"]);

        if (config != null && !string.IsNullOrWhiteSpace(recipientEmail) && !string.IsNullOrWhiteSpace(primaryUrl))
        {
            try
            {
                var emailSubject = $"[مراسلات] رفض معاملة: {subjectText}";
                var htmlBody = BuildRejectionEmailHtml(
                    recipientName: recipientName,
                    referenceNumber: referenceNumber,
                    subject: subjectText,
                    rejectedByName: rejectedByName,
                    previousStatusLabel: previousStatus.ToString(),
                    reason: trimmedReason,
                    primaryActionUrl: primaryUrl,
                    primaryActionText: primaryText,
                    secondaryUrl: secondaryUrl,
                    secondaryText: secondaryText);

                await SendHtmlEmailModernAsync(config, recipientEmail, emailSubject, htmlBody, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to send rejection email for Correspondence {Id}", correspondenceId);
            }
        
        }
        TempData["SuccessMessage"] = "تم رفض المعاملة وإعادتها لمنشئها.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });




    }





    private async Task EnsureCanApproveAsync(int correspondenceId, int empCode, CancellationToken ct)
    {
        if (User.IsInRole(AppRoles.Admin) || User.IsInRole("SuperAdmin") || User.IsInRole(AppRoles.Director))
            return;

        var classification = await db.Correspondences
            .AsNoTracking()
            .Where(c => c.Id == correspondenceId)
            .Select(c => (SecurityClassification?)c.Classification)
            .FirstOrDefaultAsync(ct);

        if (classification == null)
            throw new BusinessRuleException("المعاملة غير موجودة.");

        if (await correspondenceService.CanApproveByDelegationAsync(empCode, classification.Value, ct))
            return;

        throw new BusinessRuleException("ليست لديك صلاحية الاعتماد أو الرفض.");
    }




    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.Details)]
    public async Task<IActionResult> AcknowledgeCc(int correspondenceId, CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        var currentDeptId = await GetCurrentDepartmentIdAsync(ct);

        var recipient = await db.Set<CorrespondenceRecipient>()
            .FirstOrDefaultAsync(r =>
                r.CorrespondenceId == correspondenceId &&
                r.IsCopyTo &&
                ((currentEmpCode > 0 && r.InternalEmpCode == currentEmpCode) ||
                 (currentDeptId.HasValue && r.InternalDepartmentId == currentDeptId.Value)),
                ct);

        if (recipient == null)
            return Forbid();

        if (!recipient.IsAcknowledged)
        {
            recipient.IsAcknowledged = true;
            recipient.AcknowledgedAt = DateTime.UtcNow;

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = correspondenceId,
                EmpCode = currentEmpCode,
                Action = "CcAcknowledged",
                Details = $"CC recipient acknowledged viewing (RecipientId: {recipient.Id})",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
        }

        TempData["SuccessMessage"] = "تم تسجيل الإقرار بالاطلاع على المعاملة.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }




    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.ScanLookup)]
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

        var extractedCode = raw;
        var match = System.Text.RegularExpressions.Regex.Match(
            raw,
            @"CODE:([^|]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
        {
            extractedCode = match.Groups[1].Value.Trim();
        }

        var query = db.Correspondences.AsNoTracking().AsQueryable();
        var normalizedScope = (scope ?? string.Empty).Replace(" ", string.Empty).Trim();

        if (!string.IsNullOrWhiteSpace(normalizedScope))
        {
            if (Enum.TryParse<CorrespondenceDirection>(normalizedScope, ignoreCase: true, out var parsedDirection))
            {
                query = query.Where(c => c.Direction == parsedDirection);
            }
            else if (string.Equals(normalizedScope, "InternalMemo", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(c =>
                    c.Direction == CorrespondenceDirection.Internal ||
                    c.Direction == CorrespondenceDirection.Circular);
            }
        }

        var normalizedToken = token?.Trim();
        var correspondence = await query.FirstOrDefaultAsync(c =>
            c.ReferenceNumber == extractedCode ||
            (!string.IsNullOrWhiteSpace(normalizedToken) && c.VerificationQrToken == normalizedToken) ||
            c.VerificationQrToken == raw ||
            c.ExternalReferenceNumber == extractedCode, ct);

        if (correspondence == null)
            return Json(new { found = false, code = extractedCode });

        var actorEmpCode = correspondence.CurrentAssignedEmpCode ?? correspondence.CreatedByEmpCode;
        var empClaim = User?.FindFirst("EmpCode")?.Value;
        if (int.TryParse(empClaim, out var parsedEmpCode))
            actorEmpCode = parsedEmpCode;
        var scopeLabel = normalizedScope.Length > 0
    ? normalizedScope
    : correspondence.Direction.ToString();
        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = actorEmpCode,
            Action = "BarcodeOrQrScanned",
            Details = $"Scanned ({scopeLabel}): {correspondence.ReferenceNumber}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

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
    [RequireFunction(CorrespondenceFunctions.ConfirmReceipt)]
    public async Task<IActionResult> ConfirmReceipt(int id, CancellationToken ct = default)
    {
        var correspondence = await db.Correspondences.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (correspondence == null)
            return Json(new { success = false, message = "Correspondence not found." });

        var actorEmpCode = correspondence.CurrentAssignedEmpCode ?? correspondence.CreatedByEmpCode;
        var empClaim = User?.FindFirst("EmpCode")?.Value;
        if (int.TryParse(empClaim, out var parsedEmpCode))
        {
            actorEmpCode = parsedEmpCode;
            correspondence.CurrentAssignedEmpCode = parsedEmpCode;
        }

        if (correspondence.Status == CorrespondenceStatus.Registered ||
            correspondence.Status == CorrespondenceStatus.Dispatched)
        {
            correspondence.Status = CorrespondenceStatus.InProgress;
        }

        db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = actorEmpCode,
            Action = "ReceiptConfirmed",
            Details = $"Receipt confirmed via scan ({correspondence.ReferenceNumber}) - Status: {correspondence.Status}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        return Json(new
        {
            success = true,
            status = correspondence.Status.ToString()
        });
    }

    // POST: /Correspondence/CloseCorrespondence
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.CloseCorrespondence)]
    public async Task<IActionResult> CloseCorrespondence(
        int correspondenceId,
        string? reason,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        await correspondenceService.CloseCorrespondenceAsync(correspondenceId, currentEmpCode, reason, ct);

        TempData["SuccessMessage"] = "تم إغلاق وحفظ المعاملة في السجل.";
        return RedirectToAction(nameof(Details), new { id = correspondenceId });
    }

    // POST: /Correspondence/UploadAttachments
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.UploadAttachments)]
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
        await correspondenceService.AddAttachmentsAsync(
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
    [RequireFunction(CorrespondenceFunctions.DownloadAttachment)]
    public async Task<IActionResult> DownloadAttachmentold(int id, CancellationToken ct = default)
    {
        var att = await db.Set<CorrespondenceAttachment>()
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
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
            if (!string.Equals(hash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status409Conflict, "تم اكتشاف تعديل على الملف بعد رفعه. لا يمكن تنزيله.");
        }

        var contentType = string.IsNullOrWhiteSpace(att.ContentType) ? "application/octet-stream" : att.ContentType;
        var downloadName = string.IsNullOrWhiteSpace(att.OriginalFileName) ? Path.GetFileName(fullPath) : att.OriginalFileName;

        return PhysicalFile(fullPath, contentType, downloadName);
    }
    [RequireFunction(CorrespondenceFunctions.DownloadAttachment)]
    public Task<IActionResult> DownloadAttachment(int id, CancellationToken ct = default)
    => StreamVerifiedAttachmentAsync(id, asDownload: true, "application/octet-stream", ct);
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
        Path.Combine(env.ContentRootPath, "App_Data", "CorrespondenceFiles");

    private async Task PopulateOrganizationsAsync(CancellationToken ct)
    {
        ViewBag.Organizations = await db.ExternalOrganizations
            .AsNoTracking()
            .Where(o => o.IsActive)
            .OrderBy(o => o.NameAr)
            .ToListAsync(ct);
    }

    private async Task PopulateDepartmentsAsync(CancellationToken ct)
    {
        var departments = await directoryService.GetActiveDepartmentsAsync(ct);
        ViewBag.Departments = departments
            .GroupBy(d => d.DeptId)
            .Select(g => g.First())
            .Select(d => new DepartmentDropdownItem(d.DeptId, d.DeptName))
            .OrderBy(d => d.DeptName)
            .ToList();
    }

    private async Task PopulateEmployeesAsync(CancellationToken ct)
    {
        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        ViewBag.Employees = employees
            .Select(e => new EmployeeDropdownItem(e.EmpCode, e.FullNameAr, e.DepartmentId))
            .ToList();
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode)
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.SaveSignature)]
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
            logger.LogError(ex, "Failed to save signature for correspondence {CorrespondenceId}.", correspondenceId);
            return StatusCode(500, new { message = "حدث خطأ أثناء حفظ التوقيع؛ يرجى المحاولة مرة أخرى." });
        }
    }

    private async Task<bool> SaveSignatureAttachmentAsyncold(int correspondenceId, string signatureDataUrl, CancellationToken ct)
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

        db.Set<CorrespondenceAttachment>().Add(attachment);
        await db.SaveChangesAsync(ct);
        return true;
    }



    private async Task<bool> SaveSignatureAttachmentAsyncخخ(int correspondenceId, string signatureDataUrl, CancellationToken ct)
    {
        const string prefix = "data:image/png;base64,";
        if (!signatureDataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        byte[] imageBytes;
        try
        {
            imageBytes = Convert.FromBase64String(signatureDataUrl[prefix.Length..]);
        }
        catch
        {
            return false;
        }

        var fileName = $"sig-{correspondenceId}-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
        await using var ms = new MemoryStream(imageBytes);
        var stored = await dmsConnector.SaveAsync(ms, fileName, "image/png", correspondenceId, "Signatures", ct);

        var empCode = GetCurrentEmployeeCode();
        var attachment = new CorrespondenceAttachment
        {
            CorrespondenceId = correspondenceId,
            Description = "Electronic Signature",
            OriginalFileName = fileName,
            StoragePath = stored.RelativeStoragePath,
            ContentType = "image/png",
            FileSizeBytes = stored.SizeBytes,
            AttachmentRole = "ElectronicSignature",
            Language = "ar",
            Version = 1,
            Sha256Hash = stored.Sha256Hex,
            UploadedByEmpCode = empCode,
            UploadedAt = DateTime.UtcNow
        };

        db.Set<CorrespondenceAttachment>().Add(attachment);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<bool> SaveSignatureAttachmentAsync(int correspondenceId, string signatureDataUrl, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(signatureDataUrl))
            return false;

        var commaIdx = signatureDataUrl.IndexOf(',');
        if (commaIdx < 0)
            return false;

        var header = signatureDataUrl[..commaIdx];
        if (!header.Contains("base64", StringComparison.OrdinalIgnoreCase) ||
            !header.Contains("image/png", StringComparison.OrdinalIgnoreCase))
            return false;

        byte[] imageBytes;
        try
        {
            imageBytes = Convert.FromBase64String(signatureDataUrl[(commaIdx + 1)..].Trim());
            if (imageBytes.Length == 0)
                return false;
        }
        catch
        {
            return false;
        }

        var utcNow = DateTime.UtcNow;
        var fileName = $"sig-{correspondenceId}-{utcNow:yyyyMMddHHmmss}.png";
        await using var ms = new MemoryStream(imageBytes);
        var stored = await dmsConnector.SaveAsync(ms, fileName, "image/png", correspondenceId, "Signatures", ct);

        var empCode = GetCurrentEmployeeCode();
        var nextVersion = await db.Set<CorrespondenceAttachment>()
            .Where(a => a.CorrespondenceId == correspondenceId && a.AttachmentRole == "ElectronicSignature")
            .Select(a => (int?)a.Version)
            .MaxAsync(ct) ?? 0;

        var sha256Hex = !string.IsNullOrWhiteSpace(stored.Sha256Hex)
            ? stored.Sha256Hex.Trim().ToUpperInvariant()
            : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(imageBytes));

        var attachment = new CorrespondenceAttachment
        {
            CorrespondenceId = correspondenceId,
            Description = "Electronic Signature",
            OriginalFileName = fileName,
            StoragePath = stored.RelativeStoragePath,
            ContentType = "image/png",
            FileSizeBytes = stored.SizeBytes,
            AttachmentRole = "ElectronicSignature",
            Language = "ar",
            Version = nextVersion + 1,
            Sha256Hash = sha256Hex,
            UploadedByEmpCode = empCode,
            UploadedAt = utcNow
        };

        db.Set<CorrespondenceAttachment>().Add(attachment);
        await db.SaveChangesAsync(ct);
        return true;
    }

    [HttpGet]
    public async Task<IActionResult> GetMySignatures(CancellationToken ct)
    {
        var empCode = GetCurrentEmployeeCode();
        if (string.IsNullOrWhiteSpace(empCode.ToString()))
            return Json(Array.Empty<object>());

        var items = await db.Set<CorrespondenceAttachment>()
            .Where(a => a.AttachmentRole == "ElectronicSignature" && a.UploadedByEmpCode == empCode)
            .OrderByDescending(a => a.UploadedAt)
            .Take(30)
            .Select(a => new
            {
                a.Id,
                a.OriginalFileName,
                a.CorrespondenceId,
                a.UploadedAt,
                previewUrl = Url.Action(nameof(PreviewAttachment), new { id = a.Id })
            })
            .ToListAsync(ct);

        return Json(items);
    }

    // GET: /Correspondence/PreviewAttachment/10
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.PreviewAttachment)]
    public async Task<IActionResult> PreviewAttachmentold(int id, CancellationToken ct = default)
    {
        var att = await db.Set<CorrespondenceAttachment>()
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
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
            if (!string.Equals(hash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status409Conflict, "تم اكتشاف تعديل على الملف بعد رفعه.");
        }

        var contentType = string.IsNullOrWhiteSpace(att.ContentType) ? "image/png" : att.ContentType;
        return PhysicalFile(fullPath, contentType);
    }

    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.PreviewAttachment)]
    public Task<IActionResult> PreviewAttachment(int id, CancellationToken ct = default)
    => StreamVerifiedAttachmentAsync(id, asDownload: false, "image/png", ct);




    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.SaveSignedDocument)]
    public async Task<IActionResult> SaveSignedDocumentoooooooold(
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
            var maxVer = await db.Set<CorrespondenceAttachment>()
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

        db.Set<CorrespondenceAttachment>().Add(attachment);
        await db.SaveChangesAsync(ct);

        return Ok(new { message = "تم حفظ المستند الموقّع بنجاح؛ يمكنكِ الآن إتمام التحويل." });
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.SaveSignedDocument)]
    public async Task<IActionResult> SaveSignedDocumentخمخمخمخمخ(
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

        var fileName = $"signed-doc-{correspondenceId}-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
        await using var ms = new MemoryStream(imageBytes);
        var stored = await dmsConnector.SaveAsync(ms, fileName, "image/png", correspondenceId, "SignedDocuments", ct);

        var empCode = GetCurrentEmployeeCode();
        var nextVersion = 1;
        if (sourceAttachmentId.HasValue)
        {
            var maxVer = await db.Set<CorrespondenceAttachment>()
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
            StoragePath = stored.RelativeStoragePath,
            ContentType = "image/png",
            FileSizeBytes = stored.SizeBytes,
            AttachmentRole = "SignedDocument",
            Language = "ar",
            Version = nextVersion,
            Sha256Hash = stored.Sha256Hex,
            UploadedByEmpCode = empCode,
            UploadedAt = DateTime.UtcNow
        };

        db.Set<CorrespondenceAttachment>().Add(attachment);
        await db.SaveChangesAsync(ct);

        return Ok(new { message = "تم حفظ المستند الموقّع بنجاح؛ يمكنكِ الآن إتمام التحويل." });
    }





    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.SaveSignedDocument)]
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

        var exists = await db.Correspondences
            .AsNoTracking()
            .AnyAsync(c => c.Id == correspondenceId, ct);
        if (!exists)
            return NotFound(new { message = "المعاملة غير موجودة." });

        try
        {
            var fileName = $"signed-doc-{correspondenceId}-{DateTime.UtcNow:yyyyMMddHHmmss}.png";
            await using var ms = new MemoryStream(imageBytes, writable: false);
            ms.Position = 0;

            var stored = await dmsConnector.SaveAsync(ms, fileName, "image/png", correspondenceId, "SignedDocuments", ct);

            var empCode = GetCurrentEmployeeCode();
            var maxVer = await db.Set<CorrespondenceAttachment>()
                .Where(a => a.CorrespondenceId == correspondenceId && a.AttachmentRole == "SignedDocument")
                .Select(a => (int?)a.Version)
                .MaxAsync(ct) ?? 0;

            var attachment = new CorrespondenceAttachment
            {
                CorrespondenceId = correspondenceId,
                Description = sourceAttachmentId.HasValue
                    ? $"Signed Document (from Attachment #{sourceAttachmentId.Value})"
                    : "Signed Document Before Routing",
                OriginalFileName = fileName,
                StoragePath = stored.RelativeStoragePath,
                ContentType = "image/png",
                FileSizeBytes = stored.SizeBytes,
                AttachmentRole = "SignedDocument",
                Language = "ar",
                Version = maxVer + 1,
                Sha256Hash = stored.Sha256Hex,
                UploadedByEmpCode = empCode,
                UploadedAt = DateTime.UtcNow
            };

            db.Set<CorrespondenceAttachment>().Add(attachment);
            await db.SaveChangesAsync(ct);

            return Ok(new
            {
                message = "تم حفظ المستند الموقّع بنجاح؛ يمكنكِ الآن إتمام التحويل.",
                attachmentId = attachment.Id,
                version = attachment.Version
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save signed document for correspondence {CorrespondenceId}.", correspondenceId);
            return StatusCode(500, new { message = "تعذر حفظ المستند الموقّع. حاولي مرة أخرى." });
        }
    }
    private async Task<IActionResult> StreamVerifiedAttachmentAsync(
    int id,
    bool asDownload,
    string fallbackContentType,
    CancellationToken ct)
    {



        var att = await db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);



        if (att == null || string.IsNullOrWhiteSpace(att.StoragePath))
            return NotFound();


        var corr = await db.Correspondences
    .AsNoTracking()
    .Include(c => c.Recipients)
    .FirstOrDefaultAsync(c => c.Id == att.CorrespondenceId, ct);

        if (corr == null || !CanViewCorrespondenceContent(corr))
            return Forbid();



        var stream = await dmsConnector.OpenReadAsync(att.StoragePath, ct);
        if (stream is null)
            return NotFound();

        if (!string.IsNullOrWhiteSpace(att.Sha256Hash))
        {
            var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
            byte[] hashBytes;
            if (stream.CanSeek)
            {
                stream.Position = 0;
                hashBytes = await SHA256.HashDataAsync(stream, ct);
                stream.Position = 0;
            }

            else
            {
                // احتياط لو الـ stream لا يدعم Seek: انسخه إلى MemoryStream أو أعد فتحه
                await using (stream)
                {
                    await using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms, ct);
                    ms.Position = 0;
                    hashBytes = await SHA256.HashDataAsync(ms, ct);

                    var actualNonSeekHash = Convert.ToHexString(hashBytes);
                    if (!string.Equals(actualNonSeekHash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                    {
                        return StatusCode(
                            StatusCodes.Status409Conflict,
                            asDownload
                                ? "تم اكتشاف تعديل على الملف بعد رفعه. لا يمكن تنزيله."
                                : "تم اكتشاف تعديل على الملف بعد رفعه.");
                    }

                    var outputMs = new MemoryStream(ms.ToArray());
                    var ctOut = string.IsNullOrWhiteSpace(att.ContentType) ? fallbackContentType : att.ContentType;
                    return asDownload
                        ? File(outputMs, ctOut, string.IsNullOrWhiteSpace(att.OriginalFileName) ? Path.GetFileName(att.StoragePath) : att.OriginalFileName)
                        : File(outputMs, ctOut);
                }
            }

            if (!string.Equals(actualHash, att.Sha256Hash, StringComparison.OrdinalIgnoreCase))
            {
                await stream.DisposeAsync();
                return StatusCode(
                    StatusCodes.Status409Conflict,
                    asDownload
                        ? "تم اكتشاف تعديل على الملف بعد رفعه. لا يمكن تنزيله."
                        : "تم اكتشاف تعديل على الملف بعد رفعه.");
            }

        }

        var contentType = string.IsNullOrWhiteSpace(att.ContentType) ? fallbackContentType : att.ContentType;

        if (!asDownload)
            return File(stream, contentType);

        var downloadName = string.IsNullOrWhiteSpace(att.OriginalFileName)
            ? Path.GetFileName(att.StoragePath)
            : att.OriginalFileName;

        return File(stream, contentType, downloadName);
    }

    private async Task PopulateDocumentTemplatesAsync(string? directionFilter, CancellationToken ct)
    {
        var templates = await db.DocumentTemplates
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(directionFilter))
        {
            var target = directionFilter.Trim();
            templates = templates
                .Where(t =>
                    string.Equals(t.Direction, "Both", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.Direction, target, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        ViewBag.DocumentTemplates = templates;
    }
    private async Task PopulateDocumentTemplatesAsyncold(string? directionFilter, CancellationToken ct)
    {
        var query = db.DocumentTemplates
            .AsNoTracking()
            .Where(t => t.IsActive);

        if (!string.IsNullOrWhiteSpace(directionFilter))
        {
            query = query.Where(t =>
                t.Direction == "Both" ||
                t.Direction.Equals(directionFilter, StringComparison.OrdinalIgnoreCase));
        }

        ViewBag.DocumentTemplates = await query
            .OrderBy(t => t.Id)
            .ToListAsync(ct);
    }
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Verify(int id, string? token = null, CancellationToken ct = default)
    {
        var item = await db.Correspondences
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (item == null)
        {
            ViewBag.VerifyStatus = "notFound";
            return View();
        }

        if (!string.IsNullOrWhiteSpace(item.VerificationQrToken) &&
            !FixedTimeEqualsUtf8(item.VerificationQrToken.Trim(), (token ?? string.Empty).Trim()))
        {
            ViewBag.VerifyStatus = "invalid";
            return View(item);
        }

        var sealedAttachments = await db.Set<CorrespondenceAttachment>()
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .ToListAsync(ct);

        var issuerName = item.CreatedByEmpCode.ToString();
        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        var issuerEmp = employees.FirstOrDefault(e => e.EmpCode == item.CreatedByEmpCode);
        if (issuerEmp != null && !string.IsNullOrWhiteSpace(issuerEmp.FullNameAr))
            issuerName = issuerEmp.FullNameAr;

        var formattedFingerprint = ComputeSealedFingerprint(item, sealedAttachments, out var fullSha256Hex);

        ViewBag.VerifyStatus = "valid";
        ViewBag.IssuerName = issuerName;
        ViewBag.Fingerprint = formattedFingerprint;
        ViewBag.DocumentSha256 = fullSha256Hex;
        ViewBag.SealedAttachmentsCount = sealedAttachments.Count(a => IsSealedRole(a.AttachmentRole));
        ViewBag.DetailsUrl = Url.Action(nameof(Details), "Correspondence", new { id = item.Id });

        return View(item);
    }

    private static bool FixedTimeEqualsUtf8(string left, string right)
    {
        var leftBytes = System.Text.Encoding.UTF8.GetBytes(left);
        var rightBytes = System.Text.Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static bool IsSealedRole(string? role) =>
        !string.IsNullOrWhiteSpace(role) &&
        (role.Equals("SignedDocument", StringComparison.OrdinalIgnoreCase) ||
         role.Equals("ElectronicSignature", StringComparison.OrdinalIgnoreCase) ||
         role.Equals("Original", StringComparison.OrdinalIgnoreCase) ||
         role.Equals("Scan", StringComparison.OrdinalIgnoreCase));



    private static bool IsCcRecipientEntry(CorrespondenceRecipient r, int currentEmpCode, int? currentDeptId)
    {
        if (!r.IsCopyTo)
            return false;

        var matchEmp = currentEmpCode > 0 && r.InternalEmpCode.HasValue && r.InternalEmpCode.Value == currentEmpCode;
        var matchDept = currentDeptId.HasValue && r.InternalDepartmentId.HasValue && r.InternalDepartmentId.Value == currentDeptId.Value;

        return matchEmp || matchDept;
    }

    private async Task<bool> IsCcRecipientAsync(Correspondence corr, CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        var currentDeptId = await GetCurrentDepartmentIdAsync(ct);

        if (corr.Recipients is { Count: > 0 })
        {
            return corr.Recipients.Any(r => IsCcRecipientEntry(r, currentEmpCode, currentDeptId));
        }

        return await db.Set<CorrespondenceRecipient>()
            .AsNoTracking()
            .Where(r => r.CorrespondenceId == corr.Id && r.IsCopyTo)
            .AnyAsync(r =>
                (currentEmpCode > 0 && r.InternalEmpCode == currentEmpCode) ||
                (currentDeptId.HasValue && r.InternalDepartmentId == currentDeptId.Value),
                ct);
    }

    private async Task<bool> CanViewCorrespondenceContentAsync(Correspondence corr, CancellationToken ct = default)
    {
        if (User.IsInRole(AppRoles.Admin) || User.IsInRole("SuperAdmin") || User.IsInRole(AppRoles.Director))
            return true;

        var currentEmpCode = GetCurrentEmployeeCode();
        if (currentEmpCode <= 0)
            return false;

        if (corr.CreatedByEmpCode == currentEmpCode)
            return true;

        if (corr.CurrentAssignedEmpCode.HasValue && corr.CurrentAssignedEmpCode.Value == currentEmpCode)
            return true;

        return await IsCcRecipientAsync(corr, ct);
    }


    private bool CanViewCorrespondenceContent(Correspondence corr)
    {
        if (User.IsInRole(AppRoles.Admin) || User.IsInRole("SuperAdmin") || User.IsInRole(AppRoles.Director))
            return true;

        var currentEmpCode = GetCurrentEmployeeCode();
        if (currentEmpCode <= 0)
            return false;

        if (corr.CreatedByEmpCode == currentEmpCode)
            return true;

        if (corr.CurrentAssignedEmpCode.HasValue && corr.CurrentAssignedEmpCode.Value == currentEmpCode)
            return true;

        // ملاحظة: يعتمد على أن corr.Recipients محمّلة مسبقاً؛ وإلا استخدمي CanViewCorrespondenceContentAsync
        return corr.Recipients?.Any(r => r.IsCopyTo && r.InternalEmpCode == currentEmpCode) == true;
    }
    private async Task<bool> CanActOnCorrespondenceAsync(Correspondence corr, CancellationToken ct = default)
    {
        if (User.IsInRole(AppRoles.Admin) || User.IsInRole("SuperAdmin") || User.IsInRole(AppRoles.Director))
            return true;

        var currentEmpCode = GetCurrentEmployeeCode();
        if (currentEmpCode <= 0)
            return false;

        if (corr.CreatedByEmpCode == currentEmpCode)
            return true;

        if (corr.CurrentAssignedEmpCode.HasValue && corr.CurrentAssignedEmpCode.Value == currentEmpCode)
            return true;

        var currentDeptId = await GetCurrentDepartmentIdAsync(ct);

        if (corr.Recipients is { Count: > 0 })
        {
            return corr.Recipients.Any(r =>
                !r.IsCopyTo &&
                ((r.InternalEmpCode.HasValue && r.InternalEmpCode.Value == currentEmpCode) ||
                 (currentDeptId.HasValue && r.InternalDepartmentId.HasValue && r.InternalDepartmentId.Value == currentDeptId.Value)));
        }

        return false;
    }

    private async Task<int?> GetCurrentDepartmentIdAsync(CancellationToken ct = default)
    {
        var deptClaim = User.FindFirst("DepartmentId")?.Value
            ?? User.FindFirst("DeptId")?.Value;
        if (int.TryParse(deptClaim, out var claimDeptId) && claimDeptId > 0)
            return claimDeptId;

        var empCode = GetCurrentEmployeeCode();
        if (empCode <= 0)
            return null;

        var dept = await directoryService.GetDepartmentByEmployeeCodeAsync(empCode, ct);
        return dept?.DeptId > 0 ? dept.DeptId : null;


    }

    private static async Task SendHtmlEmailViaSmtpAsync(
    IConfiguration config,
    string toEmail,
    string subject,
    string htmlBody,
    CancellationToken ct = default)
    {
        var host = config["Smtp:Host"];
        var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
        var enableSsl = !bool.TryParse(config["Smtp:EnableSsl"], out var ssl) || ssl;
        var userName = config["Smtp:UserName"];
        var password = config["Smtp:Password"];
        var fromAddress = config["Smtp:From"] ?? userName;
        var fromDisplayName = config["Smtp:FromDisplayName"] ?? "مراسلات";

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromAddress))
            return;

        using var message = new System.Net.Mail.MailMessage
        {
            From = new System.Net.Mail.MailAddress(fromAddress, fromDisplayName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(toEmail);

        using var client = new System.Net.Mail.SmtpClient(host, port)
        {
            EnableSsl = enableSsl
        };

        if (!string.IsNullOrWhiteSpace(userName))
        {
            client.Credentials = new System.Net.NetworkCredential(userName, password);
        }

        ct.ThrowIfCancellationRequested();
        await client.SendMailAsync(message);
    }
    public static string BuildRejectionEmailHtml(
    string recipientName,
    string referenceNumber,
    string subject,
    string rejectedByName,
    string previousStatusLabel,
    string reason,
    string primaryActionUrl,
    string primaryActionText,
    string? secondaryUrl = null,
    string? secondaryText = null)
    {
        var encRecipient = System.Net.WebUtility.HtmlEncode(recipientName);
        var encRef = System.Net.WebUtility.HtmlEncode(referenceNumber);
        var encSubject = System.Net.WebUtility.HtmlEncode(subject);
        var encBy = System.Net.WebUtility.HtmlEncode(rejectedByName);
        var encPrevStatus = System.Net.WebUtility.HtmlEncode(previousStatusLabel);
        var encReason = System.Net.WebUtility.HtmlEncode(reason);
        var encPrimaryUrl = System.Net.WebUtility.HtmlEncode(primaryActionUrl);
        var encPrimaryText = System.Net.WebUtility.HtmlEncode(primaryActionText);

        var secondaryLinkHtml = string.IsNullOrWhiteSpace(secondaryUrl)
            ? string.Empty
            : $@"<div style=""margin-top:10px;"">
               <a href=""{System.Net.WebUtility.HtmlEncode(secondaryUrl)}""
                  style=""color:#0f5132; font-size:13px; text-decoration:underline;"">
                   {System.Net.WebUtility.HtmlEncode(secondaryText ?? "عرض التفاصيل")}
               </a>
           </div>";

        return $@"<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
  <meta charset=""utf-8"" />
</head>
<body style=""margin:0; padding:16px; background:#f4f6f5; font-family:Tahoma, Arial, sans-serif; color:#1f2937;"">
  <table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""max-width:780px; margin:0 auto; background:#ffffff; border:1px solid #d1d5db;"">
    <!-- Header -->
    <tr>
      <td style=""background:#0f5132; color:#ffffff; text-align:center; padding:14px 16px;"">
        <div style=""font-size:20px; font-weight:700; line-height:1.3;"">مراسلات</div>
        <div style=""font-size:12px; color:#d1fae5; margin-top:2px;"">Morasalat · نظام المراسلات الإلكترونية</div>
      </td>
    </tr>

    <!-- Greeting & Intro -->
    <tr>
      <td style=""padding:16px 20px 8px; font-size:14px;"">
        مرحباً <strong>{encRecipient}</strong>.
      </td>
    </tr>
    <tr>
      <td style=""padding:4px 20px 16px; font-size:14px; border-bottom:1px solid #e5e7eb;"">
        نحيطكم علماً بأنه قد تم <strong>رفض المعاملة</strong> وإعادتها من قِبل <strong>{encBy}</strong>.
      </td>
    </tr>

    <!-- Details Table -->
    <tr>
      <td style=""padding:16px 20px;"">
        <table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""8"" style=""border-collapse:collapse; background:#fafaf9; border:1px solid #e5e7eb; font-size:13px;"">
          <tr>
            <td style=""width:150px; color:#4b5563; border-bottom:1px solid #e5e7eb;"">رقم القيد:</td>
            <td style=""font-weight:700; border-bottom:1px solid #e5e7eb;"">{encRef}</td>
          </tr>
          <tr>
            <td style=""color:#4b5563; border-bottom:1px solid #e5e7eb;"">الموضوع:</td>
            <td style=""font-weight:700; border-bottom:1px solid #e5e7eb;"">{encSubject}</td>
          </tr>
          <tr>
            <td style=""color:#4b5563; border-bottom:1px solid #e5e7eb;"">الحالة قبل الرفض:</td>
            <td style=""font-weight:700; color:#991b1b; border-bottom:1px solid #e5e7eb;"">{encPrevStatus}</td>
          </tr>
          <tr>
            <td style=""color:#4b5563;"">بواسطة:</td>
            <td style=""font-weight:700;"">{encBy}</td>
          </tr>
        </table>
      </td>
    </tr>

    <!-- Reason / Notes Bar -->
    <tr>
      <td style=""padding:0 20px 16px;"">
        <div style=""background:#fef2f2; border-right:4px solid #dc2626; padding:10px 12px; font-size:13px; color:#7f1d1d;"">
          <strong>سبب الرفض / الملاحظات:</strong> {encReason}
        </div>
      </td>
    </tr>

    <!-- CTA Button -->
    <tr>
      <td style=""padding:4px 20px 20px; text-align:center;"">
        <a href=""{encPrimaryUrl}""
           style=""display:inline-block; background:#0f5132; color:#ffffff; text-decoration:none; font-weight:700; font-size:14px; padding:10px 22px; border-radius:4px;"">
          {encPrimaryText}
        </a>
        {secondaryLinkHtml}
      </td>
    </tr>

    <!-- Footer -->
    <tr>
      <td style=""background:#f9fafb; border-top:1px solid #e5e7eb; padding:12px 16px; text-align:center; font-size:11.5px; color:#6b7280;"">
        هذا إشعار آلي صادر من نظام مراسلات، يرجى عدم الرد على هذا البريد.
      </td>
    </tr>
  </table>
</body>
</html>";
    }





    [HttpGet]
    [Authorize]
    [RequireFunction(CorrespondenceFunctions.RouteAction)]
    public async Task<IActionResult> ConfirmResumeFromRejection(
    int id,
    CorrespondenceStatus targetStatus,
    long exp,
    string token,
    bool goToEditMemo = false,
    CancellationToken ct = default)
    {
        if (!TryValidateResumeToken(id, targetStatus, exp, token, out var errorMessage))
        {
            TempData["ErrorMessage"] = errorMessage;
            return RedirectToAction(nameof(Details), new { id });
        }

        var corr = await db.Correspondences
            .AsNoTracking()
            .Include(c => c.Recipients)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();

        ViewBag.CorrespondenceId = id;
        ViewBag.ReferenceNumber = string.IsNullOrWhiteSpace(corr.ReferenceNumber) ? $"#{corr.Id}" : corr.ReferenceNumber;
        ViewBag.Subject = corr.SubjectAr ?? corr.SubjectEn ?? corr.SubjectFr ?? ViewBag.ReferenceNumber;
        ViewBag.CurrentStatus = corr.Status.ToString();
        ViewBag.TargetStatus = targetStatus;
        ViewBag.Exp = exp;
        ViewBag.Token = token;
        ViewBag.GoToEditMemo = goToEditMemo;

        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    [RequireFunction(CorrespondenceFunctions.RouteAction)]
    public async Task<IActionResult> ResumeFromRejection(
        int id,
        CorrespondenceStatus targetStatus,
        long exp,
        string token,
        bool goToEditMemo = false,
        CancellationToken ct = default)
    {
        if (!TryValidateResumeToken(id, targetStatus, exp, token, out var errorMessage))
        {
            TempData["ErrorMessage"] = errorMessage;
            return RedirectToAction(nameof(Details), new { id });
        }

        var corr = await db.Correspondences
            .Include(c => c.Recipients)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (corr == null)
            return NotFound();

        if (!await CanActOnCorrespondenceAsync(corr, ct))
            return Forbid();

        var nextStatus = targetStatus is CorrespondenceStatus.InProgress or CorrespondenceStatus.PendingApproval
            ? targetStatus
            : CorrespondenceStatus.InProgress;

        var empCode = GetCurrentEmployeeCode();
        var oldStatus = corr.Status;

        if (corr.Status != nextStatus)
        {
            corr.Status = nextStatus;
            corr.CurrentAssignedEmpCode = empCode;

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = corr.Id,
                EmpCode = empCode,
                Action = "ResumedFromRejection",
                Details = $"Status updated from {oldStatus} to {nextStatus} via confirmed email link click.",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
        }

        TempData["SuccessMessage"] = nextStatus == CorrespondenceStatus.PendingApproval
            ? "تم تأكيد النقرة وإعادة المعاملة إلى حالة (بانتظار الاعتماد)."
            : "تم تأكيد النقرة وإعادة المعاملة إلى حالة (قيد المعالجة).";

        if (goToEditMemo)
            return RedirectToAction(nameof(CreateInternalMemo), new { id = corr.Id, edit = true });

        return RedirectToAction(nameof(Details), new { id = corr.Id });
    }

    private bool TryValidateResumeToken(
        int id,
        CorrespondenceStatus targetStatus,
        long exp,
        string? token,
        out string errorMessage)
    {
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(token))
        {
            errorMessage = "رابط الإجراء غير مكتمل.";
            return false;
        }

        if (exp <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            errorMessage = "انتهت صلاحية رابط الإجراء في البريد الإلكتروني.";
            return false;
        }

        var config = HttpContext.RequestServices.GetService<IConfiguration>();
        var signingKey = config?["EmailActionSigningKey"] ?? "CHANGE_ME_IN_SECRETS";
        var payload = $"{id}:{(int)targetStatus}:{exp}";
        var expectedToken = SignResumeToken(payload, signingKey);

        if (!FixedTimeEqualsUtf8(expectedToken, token.Trim()))
        {
            errorMessage = "رمز التحقق الخاص بالرابط غير صحيح.";
            return false;
        }

        return true;
    }


    public static async Task SendHtmlEmailModernAsync(
    IConfiguration config,
    string toEmail,
    string subject,
    string htmlBody,
    CancellationToken ct = default)
{
    var enabled = bool.TryParse(config["Smtp:Enabled"], out var isEnabled) && isEnabled;
    if (!enabled)
        return;

    var host = config["Smtp:Host"];
    if (string.IsNullOrWhiteSpace(host))
        return;

    var port = int.TryParse(config["Smtp:Port"], out var p) ? p : 587;
    var enableSsl = !bool.TryParse(config["Smtp:EnableSsl"], out var ssl) || ssl;

    var message = new MimeMessage();
    message.From.Add(new MailboxAddress(
        config["Smtp:FromDisplayName"] ?? "مراسلات",
        config["Smtp:From"]!));
    message.To.Add(MailboxAddress.Parse(toEmail));
    message.Subject = subject;
    message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

    using var client = new SmtpClient();
    client.Timeout = 15000;

    // فقط في بيئة التطوير/الشبكة الداخلية لو الشهادة غير موثوقة في مخزن Windows:
    // client.ServerCertificateValidationCallback = (s, c, h, e) => true;

    var socketOptions = port == 465
        ? SecureSocketOptions.SslOnConnect
        : (enableSsl ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.None);

    await client.ConnectAsync(host, port, socketOptions, ct);

    var userName = config["Smtp:UserName"];
    var password = config["Smtp:Password"];
    if (!string.IsNullOrWhiteSpace(userName) && !string.IsNullOrWhiteSpace(password))
    {
        await client.AuthenticateAsync(userName, password, ct);
    }

    await client.SendAsync(message, ct);
    await client.DisconnectAsync(true, ct);
}

    private static string SignResumeToken(string payload, string secret)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(
            System.Text.Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string ComputeSealedFingerprint(
    Correspondence corr,
    IEnumerable<CorrespondenceAttachment> attachments,
    out string fullSha256Hex)
    {
        // الأدوار الداخلة في الختم (عدّليها حسب تسميات مشروعك)
        var sealedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "SignedDocument",
        "ElectronicSignature",
        "Original",
        "Scan"
    };

        var sealedItems = attachments
            .Where(a => !string.IsNullOrWhiteSpace(a.AttachmentRole) && sealedRoles.Contains(a.AttachmentRole))
            // ترتيب ثابت حتى لا تتغير البصمة باختلاف ترتيب القراءة من قاعدة البيانات
            .OrderBy(a => a.Id)
            .Select(a =>
            {
                var hashPart = !string.IsNullOrWhiteSpace(a.Sha256Hash)
                    ? a.Sha256Hash.Trim().ToUpperInvariant()
                    : $"META:{a.OriginalFileName}|{a.FileSizeBytes}|v{a.Version}";
                return $"{a.Id}:{a.AttachmentRole}:v{a.Version}:{hashPart}";
            })
            .ToList();

        var sb = new StringBuilder();
        sb.Append("CORR|").Append(corr.Id)
          .Append("|REF|").Append(corr.ReferenceNumber?.Trim() ?? string.Empty)
          .Append("|TOKEN|").Append(corr.VerificationQrToken?.Trim() ?? string.Empty);

        if (sealedItems.Count > 0)
        {
            sb.Append("|FILES|").Append(string.Join(";", sealedItems));
        }
        else
        {
            // احتياط في حال عدم وجود أي ملف موقّع أو مرفق مشمول بعد
            sb.Append("|CREATED|").Append(corr.CreatedAt.ToUniversalTime().ToString("O"));
        }

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        fullSha256Hex = Convert.ToHexString(digest);

        return $"{fullSha256Hex[..4]}-{fullSha256Hex[4..8]}-{fullSha256Hex[8..12]}-{fullSha256Hex[12..16]}";
    }


}