using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PropertyHub.Api.Data;

public sealed class DatabaseHealth(PropertyHubDb db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        await db.Properties.AsNoTracking().AnyAsync(ct);
        return HealthCheckResult.Healthy();
    }
}
