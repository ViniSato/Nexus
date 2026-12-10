using Microsoft.Extensions.Diagnostics.HealthChecks;
using Nexos.Infrastructure.Persistence;

namespace Nexos.API.Health;

public sealed class DatabaseHealthCheck(NexosDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);

        return canConnect
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The application database is unavailable.");
    }
}
