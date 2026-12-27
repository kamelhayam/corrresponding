// في ملف Web/HealthChecks/CorrespondenceDbHealthCheck.cs
using Infrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Web.HealthChecks;

public sealed class CorrespondenceDbHealthCheck(CorrespondenceDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? HealthCheckResult.Healthy("Correspondence DB reachable.")
            : HealthCheckResult.Unhealthy("Cannot connect to Correspondence DB.");
    }
}