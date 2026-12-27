using System.Text;
using Domain.Entities;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Security;

namespace Web.Controllers;

public sealed record EmployeeAuditDropdownItem(int EmpCode, string FullNameAr, int? DepartmentId);
public sealed record DepartmentAuditDropdownItem(int DeptId, string DeptName);
public sealed record CorrespondenceAuditDropdownItem(int Id, string DisplayName,int? DepartmentId);
[Authorize]
public class AuditController(CorrespondenceDbContext db, IOrganizationDirectoryService directoryService) : Controller
{
    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AuditIndex)]
    public async Task<IActionResult> Index(
        int? correspondenceId,
        int? departmentId,
        int? empCode,
        string? action,
        DateTime? fromDate,
        DateTime? toDate,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 10 ? 50 : Math.Min(pageSize, 200);

        var cleanAction = NormalizeActionFilter(action);
        var deptEmpCodes = await ResolveDepartmentEmpCodesAsync(departmentId, ct);

        var query = BuildFilteredQuery(
            correspondenceId,
            departmentId,
            empCode,
            cleanAction,
            fromDate,
            toDate,
            deptEmpCodes);

        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages)
            page = totalPages;

        var items = await query
            .OrderByDescending(x => x.Timestamp)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        await LoadFilterLookupsAsync(correspondenceId, ct);


        ViewBag.CorrespondenceId = correspondenceId;
        ViewBag.DepartmentId = departmentId;
        ViewBag.EmpCode = empCode;
        ViewBag.Action = cleanAction;
        ViewBag.FromDate = fromDate;
        ViewBag.ToDate = toDate;
        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalCount = totalCount;
        ViewBag.TotalPages = totalPages;

        return View(items);
    }

    [HttpGet]
    [RequireFunction(CorrespondenceFunctions.AuditExport)]
    public async Task<IActionResult> ExportCsv(
        int? correspondenceId,
        int? departmentId,
        int? empCode,
        string? action,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken ct = default)
    {
        var cleanAction = NormalizeActionFilter(action);
        var deptEmpCodes = await ResolveDepartmentEmpCodesAsync(departmentId, ct);

        var rows = await BuildFilteredQuery(
                correspondenceId,
                departmentId,
                empCode,
                cleanAction,
                fromDate,
                toDate,
                deptEmpCodes)
            .OrderByDescending(x => x.Timestamp)
            .Take(5000)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Id,CorrespondenceId,EmpCode,Action,Details,IpAddress,TimestampUtc");

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                r.Id,
                r.CorrespondenceId,
                r.EmpCode,
                EscapeCsv(r.Action),
                EscapeCsv(r.Details),
                EscapeCsv(r.IpAddress),
                r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")));
        }

        if (correspondenceId is > 0)
        {
            var currentEmpCode = TryGetCurrentEmployeeCode();
            if (currentEmpCode is > 0)
            {
                db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
                {
                    CorrespondenceId = correspondenceId.Value,
                    EmpCode = currentEmpCode.Value,
                    Action = "AuditExportedCsv",
                    Details = $"Exported {rows.Count} audit rows (Dept={departmentId?.ToString() ?? "All"}, Action={cleanAction ?? "All"}, Emp={empCode?.ToString() ?? "All"}).",
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Timestamp = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }
        }

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var fileName = $"audit-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private async Task LoadFilterLookupsAsync(int? selectedCorrespondenceId, CancellationToken ct)
    {
        var departmentsTask = directoryService.GetActiveDepartmentsAsync(ct);
        var employeesTask = directoryService.GetActiveEmployeesAsync(ct);
        await Task.WhenAll(departmentsTask, employeesTask);

        var departments = departmentsTask.Result
            .GroupBy(d => d.DeptId)
            .Select(g => g.First())
            .Select(d => new DepartmentAuditDropdownItem(d.DeptId, d.DeptName))
            .OrderBy(d => d.DeptName)
            .ToList();

        var employees = employeesTask.Result
            .GroupBy(e => e.EmpCode)
            .Select(g => g.First())
            .Select(e => new EmployeeAuditDropdownItem(
                e.EmpCode,
                string.IsNullOrWhiteSpace(e.FullNameAr)
                    ? $"Employee #{e.EmpCode}"
                    : $"{e.EmpCode} - {e.FullNameAr.Trim()}",
                e.DepartmentId))
            .OrderBy(e => e.FullNameAr)
            .ToList();

        var correspondenceRows = await db.Correspondences.AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Take(500)
            .Select(c => new
            {
                c.Id,
                c.ReferenceNumber,
                c.SubjectAr,
                c.SubjectEn,
                c.SubjectFr,
                c.CurrentDepartmentId
            })
            .ToListAsync(ct);

        if (selectedCorrespondenceId is > 0 && correspondenceRows.All(c => c.Id != selectedCorrespondenceId.Value))
        {
            var selectedRow = await db.Correspondences.AsNoTracking()
                .Where(c => c.Id == selectedCorrespondenceId.Value)
                .Select(c => new
                {
                    c.Id,
                    c.ReferenceNumber,
                    c.SubjectAr,
                    c.SubjectEn,
                    c.SubjectFr,
                    c.CurrentDepartmentId
                })
                .FirstOrDefaultAsync(ct);

            if (selectedRow is not null)
                correspondenceRows.Add(selectedRow);
        }

        var correspondences = correspondenceRows
            .Select(c =>
            {
                var subject = !string.IsNullOrWhiteSpace(c.SubjectAr)
                    ? c.SubjectAr.Trim()
                    : (!string.IsNullOrWhiteSpace(c.SubjectEn) ? c.SubjectEn.Trim() : c.SubjectFr?.Trim());

                var label = !string.IsNullOrWhiteSpace(c.ReferenceNumber) && !string.IsNullOrWhiteSpace(subject)
                    ? $"{c.ReferenceNumber.Trim()} - {subject}"
                    : (!string.IsNullOrWhiteSpace(subject) ? subject : $"#{c.Id}");

                var shortTitle = $"#{c.Id} — {(label.Length > 60 ? label[..60] + "…" : label)}";
                return new CorrespondenceAuditDropdownItem(c.Id, shortTitle, c.CurrentDepartmentId);
            })
            .ToList();

        ViewBag.Correspondences = correspondences;
        ViewBag.Departments = departments;
        ViewBag.Employees = employees;
        ViewBag.EmployeeNames = employees.ToDictionary(e => e.EmpCode, e => e.FullNameAr);
    }
    private async Task<IReadOnlyCollection<int>?> ResolveDepartmentEmpCodesAsync(
        int? departmentId,
        CancellationToken ct)
    {
        if (departmentId is not > 0)
            return null;

        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        return employees
            .Where(e => e.DepartmentId == departmentId.Value)
            .Select(e => e.EmpCode)
            .Distinct()
            .ToArray();
    }

    private static string? NormalizeActionFilter(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
            return null;

        var term = action.Trim();
        return string.Equals(term, "Index", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(term, "ExportCsv", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(term, "All", StringComparison.OrdinalIgnoreCase)
            ? null
            : term;
    }

    private IQueryable<CorrespondenceAuditLog> BuildFilteredQuery(
        int? correspondenceId,
        int? departmentId,
        int? empCode,
        string? action,
        DateTime? fromDate,
        DateTime? toDate,
        IReadOnlyCollection<int>? departmentEmpCodes = null)
    {
        var query = db.CorrespondenceAuditLogs.AsNoTracking().AsQueryable();

        if (correspondenceId is > 0)
            query = query.Where(x => x.CorrespondenceId == correspondenceId.Value);

        if (empCode is > 0)
            query = query.Where(x => x.EmpCode == empCode.Value);

        if (departmentId is > 0)
        {
            if (departmentEmpCodes is { Count: > 0 })
                query = query.Where(x => departmentEmpCodes.Contains(x.EmpCode));
            else
                return query.Where(_ => false);
        }

        var cleanAction = NormalizeActionFilter(action);
        if (!string.IsNullOrWhiteSpace(cleanAction))
            query = query.Where(x => EF.Functions.Like(x.Action, $"%{cleanAction}%"));

        if (fromDate.HasValue)
        {
            var fromStart = fromDate.Value.Date;
            query = query.Where(x => x.Timestamp >= fromStart);
        }

        if (toDate.HasValue)
        {
            var toExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(x => x.Timestamp < toExclusive);
        }

        return query;
    }

    private int? TryGetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0 ? empCode : null;
    }

    private static string EscapeCsv(string? value)
    {
        var s = value ?? string.Empty;
        if (s.Length > 0 && s[0] is '=' or '+' or '-' or '@')
            s = "'" + s;
        return $"\"{s.Replace("\"", "\"\"")}\"";
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }
}