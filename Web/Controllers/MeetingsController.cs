using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using Web.Security;

namespace Web.Controllers;

[Authorize]
public class MeetingsController(
    CorrespondenceDbContext db,
    IOrganizationDirectoryService directoryService,
    ISlaNotificationService slaNotificationService
    ) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.MeetingsIndex)]
    public async Task<IActionResult> Index(
        string? search,
        string? status,
        int? departmentId,
        DateTime? fromDate,
        CancellationToken ct = default)
    {
        var employeesTask = directoryService.GetActiveEmployeesAsync(ct);
        var departmentsTask = directoryService.GetActiveDepartmentsAsync(ct);

        var query = db.Meetings
            .AsNoTracking()
            .Include(m => m.Correspondence)
            .Include(m => m.Attendees)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(m =>
                m.MeetingCode.Contains(term) ||
                m.Title.Contains(term) ||
                (m.Agenda != null && m.Agenda.Contains(term)) ||
                (m.Correspondence != null && m.Correspondence.ReferenceNumber.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(m => m.Status == status);

        if (departmentId is > 0)
            query = query.Where(m => m.DepartmentId == departmentId.Value);

        if (fromDate.HasValue)
            query = query.Where(m => m.StartAtUtc >= fromDate.Value.Date);

        var items = await query
            .OrderByDescending(m => m.StartAtUtc)
            .ToListAsync(ct);

        var employees = await employeesTask;
        var departments = await departmentsTask;

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.DepartmentId = departmentId;
        ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");

        ViewBag.EmployeeNames = employees.ToDictionary(e => e.EmpCode, e => e.FullNameAr);
        ViewBag.DepartmentNames = departments.ToDictionary(d => d.DeptId, d => d.DeptName);
        ViewBag.Departments = departments
            .Select(d => new SelectListItem(d.DeptName, d.DeptId.ToString(), departmentId == d.DeptId))
            .ToList();
        ViewBag.EmployeesCatalog = employees
            .Select(e => new EmployeeCatalogItem(e.EmpCode, e.FullNameAr, e.DepartmentId))
            .ToList();
        ViewBag.Correspondences = await db.Correspondences
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Take(200)
            .Select(c => new SelectListItem($"{c.ReferenceNumber} - {c.SubjectAr}", c.Id.ToString()))
            .ToListAsync(ct);

        return View(items);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.MeetingsManage)]
    public async Task<IActionResult> Create(
        Meeting model,
        int[]? attendeeEmpCodes,
        CancellationToken ct = default)
    {
        var title = model.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            TempData["ErrorMessage"] = "عنوان الاجتماع مطلوب.";
            return RedirectToAction(nameof(Index));
        }

        if (model.CorrespondenceId is > 0)
        {
            var exists = await db.Correspondences.AsNoTracking().AnyAsync(c => c.Id == model.CorrespondenceId.Value, ct);
            if (!exists)
            {
                TempData["ErrorMessage"] = "المعاملة المرتبطة غير موجودة.";
                return RedirectToAction(nameof(Index));
            }
        }

        var organizerEmpCode = GetCurrentEmployeeCode();
        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        var empMap = employees.ToDictionary(e => e.EmpCode);

        var nextSeq = await db.Meetings.CountAsync(ct) + 1;
        var meeting = new Meeting
        {
            MeetingCode = $"MTG-{DateTime.UtcNow:yyyy}-{nextSeq:0000}",
            Title = title,
            Agenda = model.Agenda?.Trim(),
            LocationOrLink = model.LocationOrLink?.Trim(),
            StartAtUtc = model.StartAtUtc == default ? DateTime.UtcNow.AddDays(1) : model.StartAtUtc.ToUniversalTime(),
            EndAtUtc = model.EndAtUtc?.ToUniversalTime(),
            OrganizerEmpCode = organizerEmpCode,
            DepartmentId = model.DepartmentId is > 0 ? model.DepartmentId : null,
            CorrespondenceId = model.CorrespondenceId is > 0 ? model.CorrespondenceId : null,
            Status = "Scheduled",
            CreatedAtUtc = DateTime.UtcNow
        };

        var codes = (attendeeEmpCodes ?? [])
            .Where(c => c > 0)
            .Append(organizerEmpCode)
            .Distinct()
            .ToList();

        foreach (var code in codes)
        {
            empMap.TryGetValue(code, out var emp);
            meeting.Attendees.Add(new MeetingAttendee
            {
                EmpCode = code,
                DepartmentId = emp?.DepartmentId,
                Role = code == organizerEmpCode ? "Chair" : "Attendee",
                AttendanceStatus = code == organizerEmpCode ? "Accepted" : "Invited"
            });
        }

        db.Meetings.Add(meeting);
        await db.SaveChangesAsync(ct);

        if (meeting.CorrespondenceId.HasValue)
        {
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = meeting.CorrespondenceId.Value,
                EmpCode = organizerEmpCode,
                Action = "MeetingScheduled",
                Details = $"Meeting {meeting.MeetingCode} ('{meeting.Title}') scheduled. Status={meeting.Status}",
                IpAddress = ip,
                Timestamp = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);

            await Web.Helpers.SlaTriggerHelper.EvaluateAndNotifyAsync(
                db,
                slaNotificationService,
                meeting.CorrespondenceId.Value,
                organizerEmpCode,
                meeting.DepartmentId,
                ip,
                recipientEmpCodes: codes,
                statusTag: meeting.Status,
                ct: ct);
        }

        TempData["SuccessMessage"] = $"تم جدولة الاجتماع برقم: {meeting.MeetingCode}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.MeetingsManage)]
    public async Task<IActionResult> SaveMinutesAndCreateTask(
        int id,
        string? minutesSummary,
        string? decisions,
        bool markCompleted,
        string? taskTitle,
        int? taskAssignedToEmpCode,
        DateTime? taskDueDate,
        PriorityLevel taskPriority = PriorityLevel.Normal,
        CancellationToken ct = default)
    {
        var meeting = await db.Meetings.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (meeting is null)
            return NotFound();

        var actorEmpCode = GetCurrentEmployeeCode();

        meeting.MinutesSummary = string.IsNullOrWhiteSpace(minutesSummary) ? meeting.MinutesSummary : minutesSummary.Trim();
        meeting.Decisions = string.IsNullOrWhiteSpace(decisions) ? meeting.Decisions : decisions.Trim();
        if (markCompleted)
            meeting.Status = "Completed";

        if (!string.IsNullOrWhiteSpace(taskTitle) && taskAssignedToEmpCode is > 0)
        {
            var employees = await directoryService.GetActiveEmployeesAsync(ct);
            var assignee = employees.FirstOrDefault(e => e.EmpCode == taskAssignedToEmpCode.Value);

            var task = new CorrespondenceTask
            {
                Title = taskTitle.Trim(),
                Description = $"ناتج عن محضر الاجتماع {meeting.MeetingCode}: {meeting.Title}",
                MeetingId = meeting.Id,
                CorrespondenceId = meeting.CorrespondenceId,
                AssignedToEmpCode = taskAssignedToEmpCode.Value,
                AssignedToDepartmentId = assignee?.DepartmentId ?? meeting.DepartmentId,
                CreatedByEmpCode = actorEmpCode,
                Priority = taskPriority,
                Status = "Open",
                DueDate = taskDueDate.HasValue
                    ? (taskDueDate.Value.Kind == DateTimeKind.Utc
                        ? taskDueDate.Value
                        : DateTime.SpecifyKind(taskDueDate.Value, DateTimeKind.Utc))
                    : null,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.CorrespondenceTasks.Add(task);

            if (meeting.CorrespondenceId.HasValue)
            {
                db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
                {
                    CorrespondenceId = meeting.CorrespondenceId.Value,
                    EmpCode = actorEmpCode,
                    Action = "MeetingTaskCreated",
                    Details = $"Task '{task.Title}' generated from meeting {meeting.MeetingCode}. Status={task.Status}",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Timestamp = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync(ct);

        if (meeting.CorrespondenceId.HasValue)
        {
            var attendeeCodes = await db.Set<MeetingAttendee>()
                .AsNoTracking()
                .Where(a => a.MeetingId == meeting.Id)
                .Select(a => a.EmpCode)
                .ToListAsync(ct);

            if (taskAssignedToEmpCode is > 0)
                attendeeCodes.Add(taskAssignedToEmpCode.Value);

            await Web.Helpers.SlaTriggerHelper.EvaluateAndNotifyAsync(
                db,
                slaNotificationService,
                meeting.CorrespondenceId.Value,
                actorEmpCode,
                meeting.DepartmentId,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                recipientEmpCodes: attendeeCodes,
                statusTag: meeting.Status,
                ct: ct);
        }

        TempData["SuccessMessage"] = "تم حفظ المحضر وتحديث حالة الاجتماع.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.MeetingsManage)]
    public async Task<IActionResult> SaveMinutesAndCreateTaskold(
        int id,
        string? minutesSummary,
        string? decisions,
        bool markCompleted,
        string? taskTitle,
        int? taskAssignedToEmpCode,
        DateTime? taskDueDate,
        PriorityLevel taskPriority = PriorityLevel.Normal,
        CancellationToken ct = default)
    {
        var meeting = await db.Meetings.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (meeting is null)
            return NotFound();

        var actorEmpCode = GetCurrentEmployeeCode();

        meeting.MinutesSummary = string.IsNullOrWhiteSpace(minutesSummary) ? meeting.MinutesSummary : minutesSummary.Trim();
        meeting.Decisions = string.IsNullOrWhiteSpace(decisions) ? meeting.Decisions : decisions.Trim();
        if (markCompleted)
            meeting.Status = "Completed";

        if (!string.IsNullOrWhiteSpace(taskTitle) && taskAssignedToEmpCode is > 0)
        {
            var employees = await directoryService.GetActiveEmployeesAsync(ct);
            var assignee = employees.FirstOrDefault(e => e.EmpCode == taskAssignedToEmpCode.Value);

            var task = new CorrespondenceTask
            {
                Title = taskTitle.Trim(),
                Description = $"ناتج عن محضر الاجتماع {meeting.MeetingCode}: {meeting.Title}",
                MeetingId = meeting.Id,
                CorrespondenceId = meeting.CorrespondenceId,
                AssignedToEmpCode = taskAssignedToEmpCode.Value,
                AssignedToDepartmentId = assignee?.DepartmentId ?? meeting.DepartmentId,
                CreatedByEmpCode = actorEmpCode,
                Priority = taskPriority,
                Status = "Open",
                DueDate = taskDueDate,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.CorrespondenceTasks.Add(task);

            if (meeting.CorrespondenceId.HasValue)
            {
                db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
                {
                    CorrespondenceId = meeting.CorrespondenceId.Value,
                    EmpCode = actorEmpCode,
                    Action = "MeetingTaskCreated",
                    Details = $"Task '{task.Title}' generated from meeting {meeting.MeetingCode}",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Timestamp = DateTime.UtcNow
                });
            }
      
        }

        await db.SaveChangesAsync(ct);
        if (meeting.CorrespondenceId.HasValue)
        {
            await Web.Helpers.SlaTriggerHelper.EvaluateAndNotifyAsync(
                db,
                slaNotificationService,
                meeting.CorrespondenceId.Value,
                actorEmpCode,
                meeting.DepartmentId,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                ct: ct);



        }

        TempData["SuccessMessage"] = "تم حفظ المحضر وتحديث حالة الاجتماع.";
        return RedirectToAction(nameof(Index));
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }
}