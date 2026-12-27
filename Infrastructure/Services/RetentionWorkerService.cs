using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

public sealed class RetentionOptions
{
    public bool Enabled { get; set; } = true;
    public bool DryRun { get; set; } = true;
    public int IntervalHours { get; set; } = 24;
    public int BatchSize { get; set; } = 100;
    public int SystemEmpCode { get; set; } = 0;
}

public sealed class RetentionWorkerService(
    IServiceScopeFactory scopeFactory,
    IOptions<RetentionOptions> optionsAccessor,
    ILogger<RetentionWorkerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = optionsAccessor.Value;
        if (!opts.Enabled)
            return;

        var interval = TimeSpan.FromHours(Math.Max(1, opts.IntervalHours));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "RetentionWorkerService cycle failed.");
            }

            await Task.Delay(interval, stoppingToken);
        }
    }

    public async Task RunCycleAsync(CancellationToken ct = default)
    {
        var opts = optionsAccessor.Value;
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CorrespondenceDbContext>();

        var policies = await db.RetentionPolicies
            .AsNoTracking()
            .Where(p => p.IsActive && p.RetentionDays > 0)
            .ToListAsync(ct);

        if (policies.Count == 0)
            return;

        var maxDays = policies.Max(p => p.RetentionDays);
        var cutoffCandidate = DateTime.UtcNow.AddDays(-maxDays);

        var candidates = await db.Correspondences
            .Where(c =>
                (c.Status == CorrespondenceStatus.Closed || c.Status == CorrespondenceStatus.Dispatched) &&
                c.CreatedAt <= cutoffCandidate)
            .OrderBy(c => c.CreatedAt)
            .Take(opts.BatchSize)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var logsAdded = 0;

        foreach (var corr in candidates)
        {
            var policy = policies.FirstOrDefault(p =>
                (p.Direction == null || p.Direction == corr.Direction) &&
                (p.Classification == null || p.Classification == corr.Classification));

            if (policy is null)
                continue;

            if (corr.CreatedAt.AddDays(policy.RetentionDays) > now)
                continue;

            var actionName = opts.DryRun ? "RetentionDryRunMatch" : "RetentionPolicyApplied";
            var details = $"Policy='{policy.Name}' ({policy.RetentionDays}d, {policy.ActionType}) matched {corr.ReferenceNumber}. DryRun={opts.DryRun}";

            if (!opts.DryRun && policy.ActionType == RetentionActionType.MoveToArchive)
                corr.Status = CorrespondenceStatus.Closed;

            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = corr.Id,
                EmpCode = opts.SystemEmpCode,
                Action = actionName,
                Details = details,
                IpAddress = "system-worker",
                Timestamp = now
            });
            logsAdded++;
        }

        if (logsAdded > 0)
            await db.SaveChangesAsync(ct);
    }
}