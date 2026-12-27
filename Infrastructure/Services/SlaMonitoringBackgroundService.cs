using Domain.Entities;
using Domain.Enums; // عدّلي الـ namespace حسب مشروعك
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

public sealed class SlaMonitorOptions
{
    public int IntervalMinutes { get; init; } = 15;
    public int WarningHoursBeforeDue { get; init; } = 24;
    public int BatchSize { get; init; } = 200;
}

public sealed class SlaMonitoringBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<SlaMonitorOptions> options,
    ILogger<SlaMonitoringBackgroundService> logger) : BackgroundService
{
    private readonly SlaMonitorOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        // تشغيل أولي بعد مهلة قصيرة للسماح باكتمال إقلاع التطبيق
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            await ScanSlaAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ScanSlaAsync(stoppingToken);
        }
    }

    private async Task ScanSlaAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CorrespondenceDbContext>();
            var directoryService = scope.ServiceProvider.GetService<IOrganizationDirectoryService>();
            var notifier = scope.ServiceProvider.GetService<ISlaNotificationService>();

            var nowUtc = DateTime.UtcNow;
            var warningThresholdUtc = nowUtc.AddHours(Math.Max(1, _options.WarningHoursBeforeDue));

            // استبعد الحالات النهائية (عدّلي القيم حسب CorrespondenceStatus لديك)
            var closedStatuses = new[]
            {
                CorrespondenceStatus.Closed
            };

            var candidates = await db.Correspondences
                .AsNoTracking()
                .Where(c => c.DueDate.HasValue
                            && !closedStatuses.Contains(c.Status)
                            && c.DueDate.Value <= warningThresholdUtc)
                .OrderBy(c => c.DueDate)
                .Take(Math.Max(10, _options.BatchSize))
                .Select(c => new
                {
                    c.Id,
                    c.ReferenceNumber,
                    c.DueDate,
                    c.CurrentAssignedEmpCode,
                    c.CreatedByEmpCode,
                    c.CurrentDepartmentId
                })
                .ToListAsync(ct);

            if (candidates.Count == 0)
                return;

            var deptNamesById = await LoadDepartmentNamesAsync(directoryService, ct);

            var candidateIds = candidates.Select(c => c.Id).ToArray();

            var existingAlerts = await db.CorrespondenceAuditLogs
                .AsNoTracking()
                .Where(a => candidateIds.Contains(a.CorrespondenceId)
                            && (a.Action == "SlaWarning" || a.Action == "SlaBreached"))
                .Select(a => new { a.CorrespondenceId, a.Action })
                .ToListAsync(ct);

            var alertSet = existingAlerts
                .Select(x => (x.CorrespondenceId, x.Action))
                .ToHashSet();

            var newLogs = new List<CorrespondenceAuditLog>();
            var pendingNotifications = new List<(CorrespondenceAuditLog Log, int? DeptId)>();

            foreach (var item in candidates)
            {
                var dueUtc = item.DueDate!.Value;
                var actorEmpCode = item.CurrentAssignedEmpCode ?? item.CreatedByEmpCode;
                var deptLabel = FormatDepartmentName(item.CurrentDepartmentId, deptNamesById);

                if (dueUtc <= nowUtc)
                {
                    if (!alertSet.Contains((item.Id, "SlaBreached")))
                    {
                        var log = new CorrespondenceAuditLog
                        {
                            CorrespondenceId = item.Id,
                            EmpCode = actorEmpCode,
                            Action = "SlaBreached",
                            Details = $"SLA breached for {item.ReferenceNumber} (DueUtc={dueUtc:yyyy-MM-dd HH:mm}, Dept={deptLabel}).",
                            IpAddress = "system-sla-monitor",
                            Timestamp = nowUtc
                        };

                        newLogs.Add(log);
                        pendingNotifications.Add((log, item.CurrentDepartmentId));
                        alertSet.Add((item.Id, "SlaBreached"));
                    }
                }
                else if (!alertSet.Contains((item.Id, "SlaWarning")))
                {
                    var log = new CorrespondenceAuditLog
                    {
                        CorrespondenceId = item.Id,
                        EmpCode = actorEmpCode,
                        Action = "SlaWarning",
                        Details = $"SLA approaching for {item.ReferenceNumber} (DueUtc={dueUtc:yyyy-MM-dd HH:mm}, Dept={deptLabel}).",
                        IpAddress = "system-sla-monitor",
                        Timestamp = nowUtc
                    };

                    newLogs.Add(log);
                    pendingNotifications.Add((log, item.CurrentDepartmentId));
                    alertSet.Add((item.Id, "SlaWarning"));
                }
            }

            if (newLogs.Count == 0)
                return;

            db.CorrespondenceAuditLogs.AddRange(newLogs);
            await db.SaveChangesAsync(ct);

            logger.LogInformation("SLA monitor recorded {Count} audit alerts.", newLogs.Count);

            if (notifier is not null)
            {
                foreach (var (log, deptId) in pendingNotifications)
                {
                    try
                    {
                        await notifier.NotifySlaAsync(log, deptId, ct);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(
                            ex,
                            "SLA audit saved, but notification failed for Correspondence {Id} ({Action}).",
                            log.CorrespondenceId,
                            log.Action);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // إغلاق طبيعي للخدمة
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while scanning correspondence SLA.");
        }
    }

    private async Task<Dictionary<int, string>> LoadDepartmentNamesAsync(
        IOrganizationDirectoryService? directoryService,
        CancellationToken ct)
    {
        if (directoryService is null)
            return [];

        try
        {
            var departments = await directoryService.GetActiveDepartmentsAsync(ct);
            return departments
                .GroupBy(d => d.DeptId)
                .ToDictionary(
                    g => g.Key,
                    g => string.IsNullOrWhiteSpace(g.First().DeptName)
                        ? "N/A"
                        : g.First().DeptName.Trim());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not resolve department names during SLA scan.");
            return [];
        }
    }

    private static string FormatDepartmentName(int? deptId, IReadOnlyDictionary<int, string> deptNamesById)
    {
        if (deptId is > 0 && deptNamesById.TryGetValue(deptId.Value, out var name) && !string.IsNullOrWhiteSpace(name))
            return name;

        return "N/A";
    }
}