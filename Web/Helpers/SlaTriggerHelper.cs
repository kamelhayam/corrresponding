using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Web.Helpers;

public static class SlaTriggerHelper
{
    public static async Task EvaluateAndNotifyAsync(
        CorrespondenceDbContext db,
        ISlaNotificationService slaNotificationService,
        int correspondenceId,
        int actorEmpCode,
        int? fallbackDepartmentId,
        string? ipAddress,
        TimeSpan? warningWindow = null,
        IEnumerable<int>? recipientEmpCodes = null,
        string? statusTag = null,
        CancellationToken ct = default)
    {
        if (correspondenceId <= 0)
            return;

        var corr = await db.Correspondences
            .AsNoTracking()
            .Where(c => c.Id == correspondenceId)
            .Select(c => new
            {
                c.Id,
                c.ReferenceNumber,
                c.Status,
                c.DueDate,
                c.CurrentDepartmentId,
                c.OriginDepartmentId
            })
            .FirstOrDefaultAsync(ct);

        if (corr is null || corr.DueDate is null)
            return;

        if (corr.Status is CorrespondenceStatus.Closed or CorrespondenceStatus.Dispatched)
            return;

        var nowUtc = DateTime.UtcNow;
        var dueUtc = corr.DueDate.Value.Kind == DateTimeKind.Utc
            ? corr.DueDate.Value
            : DateTime.SpecifyKind(corr.DueDate.Value, DateTimeKind.Utc);

        var window = warningWindow ?? TimeSpan.FromHours(24);
        string? action = null;

        if (dueUtc <= nowUtc)
            action = "SlaBreached";
        else if (dueUtc - nowUtc <= window)
            action = "SlaWarning";

        if (action is null)
            return;

        var deptId = corr.CurrentDepartmentId ?? corr.OriginDepartmentId ?? fallbackDepartmentId;
        var deptPart = deptId.HasValue ? $" DeptId={deptId.Value}" : string.Empty;
        var statusPart = string.IsNullOrWhiteSpace(statusTag) ? string.Empty : $" Status={statusTag.Trim()}";

        var prefix = action == "SlaBreached"
            ? $"SLA breached for {corr.ReferenceNumber}"
            : $"SLA approaching for {corr.ReferenceNumber}";

        var targets = (recipientEmpCodes ?? [])
            .Where(c => c > 0)
            .Append(actorEmpCode)
            .Distinct()
            .ToList();

        var logs = targets.Select(empCode => new CorrespondenceAuditLog
        {
            CorrespondenceId = corr.Id,
            EmpCode = empCode,
            Action = action,
            Details = $"{prefix} DueUtc={dueUtc:yyyy-MM-dd HH:mm}{deptPart}{statusPart}",
            IpAddress = ipAddress,
            Timestamp = nowUtc
        }).ToList();

        db.CorrespondenceAuditLogs.AddRange(logs);
        await db.SaveChangesAsync(ct);

        foreach (var log in logs)
            await slaNotificationService.NotifySlaAsync(log, deptId, ct);
    }
}