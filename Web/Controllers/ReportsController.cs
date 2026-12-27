using System.Text;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Models;
using Web.Security;

namespace Web.Controllers;

[Authorize]
public class ReportsController(
    CorrespondenceDbContext db,
    IOrganizationDirectoryService directoryService) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.ReportsIndex)]
    public async Task<IActionResult> Index(
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var from = (fromDate ?? nowUtc.AddDays(-30)).Date;
        var to = (toDate ?? nowUtc).Date;
        if (to < from)
            (from, to) = (to, from);

        var fromUtc = DateTime.SpecifyKind(from, DateTimeKind.Utc);
        var toExclusiveUtc = DateTime.SpecifyKind(to.AddDays(1), DateTimeKind.Utc);

        var departmentsTask = directoryService.GetActiveDepartmentsAsync(ct);
        var employeesTask = directoryService.GetActiveEmployeesAsync(ct);

        var corrQuery = db.Correspondences
            .AsNoTracking()
            .Where(c => c.CreatedAt >= fromUtc && c.CreatedAt < toExclusiveUtc);

        var tasksQuery = db.CorrespondenceTasks
            .AsNoTracking()
            .Where(t => t.CreatedAtUtc >= fromUtc && t.CreatedAtUtc < toExclusiveUtc);

        var meetingsQuery = db.Meetings
            .AsNoTracking()
            .Where(m => m.StartAtUtc >= fromUtc && m.StartAtUtc < toExclusiveUtc);

        var correspondences = await corrQuery.ToListAsync(ct);
        var tasks = await tasksQuery.ToListAsync(ct);
        var meetings = await meetingsQuery.ToListAsync(ct);

        var departments = await departmentsTask;
        var employees = await employeesTask;
        var empMap = employees.ToDictionary(e => e.EmpCode, e => e.FullNameAr);

        var overdueCorrRows = correspondences
            .Where(c => c.DueDate.HasValue &&
                        c.DueDate.Value < nowUtc &&
                        c.Status != CorrespondenceStatus.Dispatched &&
                        c.Status != CorrespondenceStatus.Closed)
            .Select(c => new OverdueItemRow(
                "معاملة",
                c.Id,
                c.ReferenceNumber,
                c.SubjectAr,
                c.CurrentAssignedEmpCode.HasValue && empMap.TryGetValue(c.CurrentAssignedEmpCode.Value, out var name)
                    ? $"{name} ({c.CurrentAssignedEmpCode.Value})"
                    : (c.CurrentAssignedEmpCode?.ToString() ?? "-"),
                c.DueDate!.Value));

        var overdueTaskRows = tasks
            .Where(t => t.Status != "Completed" && t.DueDate.HasValue && t.DueDate.Value < nowUtc)
            .Select(t => new OverdueItemRow(
                "مهمة",
                t.Id,
                $"TSK-{t.Id}",
                t.Title,
                empMap.TryGetValue(t.AssignedToEmpCode, out var name)
                    ? $"{name} ({t.AssignedToEmpCode})"
                    : t.AssignedToEmpCode.ToString(),
                t.DueDate!.Value));

        var workload = departments
            .Select(d => new DepartmentWorkloadRow(
                d.DeptId,
                d.DeptName,
                correspondences.Count(c => c.CurrentDepartmentId == d.DeptId || c.OriginDepartmentId == d.DeptId),
                tasks.Count(t => t.AssignedToDepartmentId == d.DeptId && t.Status != "Completed"),
                meetings.Count(m => m.DepartmentId == d.DeptId)))
            .Where(w => w.CorrespondencesCount > 0 || w.OpenTasksCount > 0 || w.MeetingsCount > 0)
            .OrderByDescending(w => w.CorrespondencesCount + w.OpenTasksCount + w.MeetingsCount)
            .ToList();

        var vm = new ReportsDashboardViewModel
        {
            FromDate = from,
            ToDate = to,
            TotalCorrespondences = correspondences.Count,
            IncomingCount = correspondences.Count(c => c.Direction == CorrespondenceDirection.Incoming),
            OutgoingCount = correspondences.Count(c => c.Direction == CorrespondenceDirection.Outgoing),
            InternalCount = correspondences.Count(c => c.Direction == CorrespondenceDirection.Internal || c.Direction == CorrespondenceDirection.Circular),
            PendingApprovalCount = correspondences.Count(c => c.Status == CorrespondenceStatus.PendingApproval),
            OverdueCorrespondencesCount = overdueCorrRows.Count(),
            TotalTasks = tasks.Count,
            OpenTasksCount = tasks.Count(t => t.Status != "Completed"),
            CompletedTasksCount = tasks.Count(t => t.Status == "Completed"),
            OverdueTasksCount = overdueTaskRows.Count(),
            TotalMeetings = meetings.Count,
            ScheduledMeetingsCount = meetings.Count(m => m.Status == "Scheduled"),
            CompletedMeetingsCount = meetings.Count(m => m.Status == "Completed"),
            ByStatus = correspondences
                .GroupBy(c => c.Status)
                .ToDictionary(g => g.Key, g => g.Count()),
            DepartmentWorkload = workload,
            OverdueItems = overdueCorrRows
                .Concat(overdueTaskRows)
                .OrderBy(x => x.DueDateUtc)
                .Take(50)
                .ToList()
        };

        return View(vm);
    }

    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.ReportsExport)]
    public async Task<IActionResult> ExportWorkloadCsv(
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var from = (fromDate ?? nowUtc.AddDays(-30)).Date;
        var to = (toDate ?? nowUtc).Date;
        if (to < from)
            (from, to) = (to, from);

        var fromUtc = DateTime.SpecifyKind(from, DateTimeKind.Utc);
        var toExclusiveUtc = DateTime.SpecifyKind(to.AddDays(1), DateTimeKind.Utc);

        var departments = await directoryService.GetActiveDepartmentsAsync(ct);
        var correspondences = await db.Correspondences.AsNoTracking()
            .Where(c => c.CreatedAt >= fromUtc && c.CreatedAt < toExclusiveUtc)
            .ToListAsync(ct);
        var tasks = await db.CorrespondenceTasks.AsNoTracking()
            .Where(t => t.CreatedAtUtc >= fromUtc && t.CreatedAtUtc < toExclusiveUtc)
            .ToListAsync(ct);
        var meetings = await db.Meetings.AsNoTracking()
            .Where(m => m.StartAtUtc >= fromUtc && m.StartAtUtc < toExclusiveUtc)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("DepartmentId,DepartmentName,Correspondences,OpenTasks,Meetings");

        foreach (var d in departments.OrderBy(x => x.DeptName))
        {
            var cCount = correspondences.Count(c => c.CurrentDepartmentId == d.DeptId || c.OriginDepartmentId == d.DeptId);
            var tCount = tasks.Count(t => t.AssignedToDepartmentId == d.DeptId && t.Status != "Completed");
            var mCount = meetings.Count(m => m.DepartmentId == d.DeptId);

            if (cCount == 0 && tCount == 0 && mCount == 0)
                continue;

            var safeName = $"\"{d.DeptName.Replace("\"", "\"\"")}\"";
            sb.AppendLine($"{d.DeptId},{safeName},{cCount},{tCount},{mCount}");
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"workload-{from:yyyyMMdd}-{to:yyyyMMdd}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}