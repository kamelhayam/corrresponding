using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using Web.Helpers;
using Web.Security;

namespace Web.Controllers;

public sealed record EmployeeCatalogItem(int EmpCode, string FullNameAr, int? DepartmentId);

[Authorize]
public class TasksController(
    CorrespondenceDbContext db,
    IOrganizationDirectoryService directoryService,
    ISlaNotificationService slaNotificationService) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.TasksIndex)]
    public async Task<IActionResult> Index(
        string? search,
        string? status,
        int? assignedToEmpCode,
        int? assignedToDepartmentId,
        PriorityLevel? priority,
        DateTime? dueFrom,
        DateTime? dueTo,
        bool overdueOnly = false,
        CancellationToken ct = default)
    {
        var currentEmpCode = GetCurrentEmployeeCode();
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var employeesTask = directoryService.GetActiveEmployeesAsync(ct);
        var departmentsTask = directoryService.GetActiveDepartmentsAsync(ct);

        var query = db.CorrespondenceTasks
            .AsNoTracking()
            .Include(t => t.Correspondence)
            .AsQueryable();

        if (!isAdmin)
            query = query.Where(t => t.AssignedToEmpCode == currentEmpCode || t.CreatedByEmpCode == currentEmpCode);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var isEmpCodeSearch = int.TryParse(term, out var searchedEmpCode);

            query = query.Where(t =>
                t.Title.Contains(term) ||
                (t.Description != null && t.Description.Contains(term)) ||
                (t.Correspondence != null && t.Correspondence.ReferenceNumber.Contains(term)) ||
                (isEmpCodeSearch && (t.AssignedToEmpCode == searchedEmpCode || t.CorrespondenceId == searchedEmpCode)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.Status == status);

        if (assignedToEmpCode is > 0)
            query = query.Where(t => t.AssignedToEmpCode == assignedToEmpCode.Value);

        if (assignedToDepartmentId is > 0)
            query = query.Where(t => t.AssignedToDepartmentId == assignedToDepartmentId.Value);

        if (priority.HasValue)
            query = query.Where(t => t.Priority == priority.Value);

        if (dueFrom.HasValue)
            query = query.Where(t => t.DueDate >= dueFrom.Value.Date);

        if (dueTo.HasValue)
        {
            var endOfDay = dueTo.Value.Date.AddDays(1);
            query = query.Where(t => t.DueDate < endOfDay);
        }

        if (overdueOnly)
        {
            var nowUtc = DateTime.UtcNow;
            query = query.Where(t => t.Status != "Completed" && t.DueDate.HasValue && t.DueDate.Value < nowUtc);
        }

        var items = await query
            .OrderBy(t => t.Status == "Completed" ? 1 : 0)
            .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        var employees = await employeesTask;
        var departments = await departmentsTask;

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.AssignedToEmpCode = assignedToEmpCode;
        ViewBag.AssignedToDepartmentId = assignedToDepartmentId;
        ViewBag.Priority = priority;
        ViewBag.DueFrom = dueFrom?.ToString("yyyy-MM-dd");
        ViewBag.DueTo = dueTo?.ToString("yyyy-MM-dd");
        ViewBag.OverdueOnly = overdueOnly;
        ViewBag.EmployeeNames = employees.ToDictionary(e => e.EmpCode, e => e.FullNameAr);
        ViewBag.DepartmentNames = departments.ToDictionary(d => d.DeptId, d => d.DeptName);
        ViewBag.Correspondences = await db.Correspondences
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Take(200)
            .Select(c => new SelectListItem($"{c.ReferenceNumber} - {c.SubjectAr}", c.Id.ToString()))
            .ToListAsync(ct);
        ViewBag.EmployeesCatalog = employees
            .Select(e => new EmployeeCatalogItem(e.EmpCode, e.FullNameAr, e.DepartmentId))
            .ToList();

        PopulateLookups(employees, departments, assignedToEmpCode, assignedToDepartmentId);

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.TasksManage)]
    public async Task<IActionResult> Create(CorrespondenceTask model, CancellationToken ct = default)
    {
        var title = model.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title) || model.AssignedToEmpCode <= 0)
        {
            TempData["ErrorMessage"] = "عنوان المهمة وكود الموظف المسؤول مطلوبان.";
            return RedirectToAction(nameof(Index));
        }

        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        var assignedEmployee = employees.FirstOrDefault(e => e.EmpCode == model.AssignedToEmpCode);
        if (assignedEmployee is null)
        {
            TempData["ErrorMessage"] = $"الموظف بكود ({model.AssignedToEmpCode}) غير موجود أو غير نشط.";
            return RedirectToAction(nameof(Index));
        }

        int? departmentId = model.AssignedToDepartmentId is > 0
            ? model.AssignedToDepartmentId
            : assignedEmployee.DepartmentId;

        if (departmentId is > 0)
        {
            var departments = await directoryService.GetActiveDepartmentsAsync(ct);
            if (departments.All(d => d.DeptId != departmentId.Value))
            {
                TempData["ErrorMessage"] = "الإدارة المختارة غير موجودة أو غير نشطة.";
                return RedirectToAction(nameof(Index));
            }
        }

        if (model.CorrespondenceId is > 0)
        {
            var exists = await db.Correspondences
                .AsNoTracking()
                .AnyAsync(c => c.Id == model.CorrespondenceId.Value, ct);

            if (!exists)
            {
                TempData["ErrorMessage"] = "رقم المعاملة المرتبطة غير موجود.";
                return RedirectToAction(nameof(Index));
            }
        }

        var currentEmpCode = GetCurrentEmployeeCode();
        var normalizedDueUtc = model.DueDate.HasValue
            ? (model.DueDate.Value.Kind == DateTimeKind.Utc
                ? model.DueDate.Value
                : DateTime.SpecifyKind(model.DueDate.Value, DateTimeKind.Utc))
            : (DateTime?)null;

        var task = new CorrespondenceTask
        {
            Title = title,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
            CorrespondenceId = model.CorrespondenceId is > 0 ? model.CorrespondenceId : null,
            MeetingId = model.MeetingId is > 0 ? model.MeetingId : null,
            AssignedToEmpCode = model.AssignedToEmpCode,
            AssignedToDepartmentId = departmentId,
            CreatedByEmpCode = currentEmpCode,
            Priority = model.Priority,
            Status = "Open",
            DueDate = normalizedDueUtc,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.CorrespondenceTasks.Add(task);

        if (task.CorrespondenceId.HasValue)
        {
            var deptSuffix = departmentId.HasValue ? $" DeptId={departmentId.Value}" : string.Empty;
            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = task.CorrespondenceId.Value,
                EmpCode = currentEmpCode,
                Action = "TaskCreated",
                Details = $"Task '{task.Title}' assigned to EmpCode {task.AssignedToEmpCode}. Status={task.Status}{deptSuffix}",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);

        if (task.CorrespondenceId.HasValue)
        {
            await SlaTriggerHelper.EvaluateAndNotifyAsync(
                db,
                slaNotificationService,
                task.CorrespondenceId.Value,
                currentEmpCode,
                departmentId,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                recipientEmpCodes: [task.AssignedToEmpCode, currentEmpCode],
                statusTag: task.Status,
                ct: ct);
        }

        TempData["SuccessMessage"] = "تمت إضافة المهمة بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.TasksManage)]
    public async Task<IActionResult> Complete(int id, string? notes, CancellationToken ct = default)
    {
        var task = await db.CorrespondenceTasks.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (task is null)
            return NotFound();

        var currentEmpCode = GetCurrentEmployeeCode();
        var isAdmin = User.IsInRole(AppRoles.Admin);
        if (!isAdmin && task.AssignedToEmpCode != currentEmpCode && task.CreatedByEmpCode != currentEmpCode)
            return Forbid();

        task.Status = "Completed";
        task.CompletedAtUtc = DateTime.UtcNow;
        task.CompletionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        if (task.CorrespondenceId.HasValue)
        {
            var deptSuffix = task.AssignedToDepartmentId.HasValue
                ? $" DeptId={task.AssignedToDepartmentId.Value}"
                : string.Empty;

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = task.CorrespondenceId.Value,
                EmpCode = currentEmpCode,
                Action = "TaskCompleted",
                Details = $"Task #{task.Id} ('{task.Title}') marked as Completed. Status={task.Status}{deptSuffix}",
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);

        if (task.CorrespondenceId.HasValue)
        {
            await SlaTriggerHelper.EvaluateAndNotifyAsync(
                db,
                slaNotificationService,
                task.CorrespondenceId.Value,
                currentEmpCode,
                task.AssignedToDepartmentId,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                recipientEmpCodes: [task.AssignedToEmpCode, task.CreatedByEmpCode],
                statusTag: task.Status,
                ct: ct);
        }

        TempData["SuccessMessage"] = "تم إغلاق المهمة.";
        return RedirectToAction(nameof(Index));
    }

    private void PopulateLookups(
        IReadOnlyList<DirectoryEmployee> employees,
        IReadOnlyList<DirectoryDepartment> departments,
        int? selectedEmpCode = null,
        int? selectedDepartmentId = null)
    {
        ViewBag.Employees = employees
            .Select(e => new SelectListItem($"{e.FullNameAr} ({e.EmpCode})", e.EmpCode.ToString()))
            .ToList();

        ViewBag.Departments = departments
            .Select(d => new SelectListItem(d.DeptName, d.DeptId.ToString()))
            .ToList();

        ViewBag.FilterEmployees = employees
            .Select(e => new SelectListItem(
                $"{e.FullNameAr} ({e.EmpCode})",
                e.EmpCode.ToString(),
                selectedEmpCode.HasValue && e.EmpCode == selectedEmpCode.Value))
            .ToList();

        ViewBag.FilterDepartments = departments
            .Select(d => new SelectListItem(
                d.DeptName,
                d.DeptId.ToString(),
                selectedDepartmentId.HasValue && d.DeptId == selectedDepartmentId.Value))
            .ToList();
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }

    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.TasksIndex)]
    public async Task<IActionResult> EmployeesByDepartment(int? departmentId, CancellationToken ct = default)
    {
        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        var filtered = departmentId is > 0
            ? employees.Where(e => e.DepartmentId == departmentId.Value)
            : employees;

        return Json(filtered.Select(e => new
        {
            e.EmpCode,
            e.FullNameAr,
            e.DepartmentId
        }));
    }
}