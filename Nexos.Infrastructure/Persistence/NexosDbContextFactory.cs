using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Nexos.Infrastructure;

namespace Nexos.Infrastructure.Persistence;

public sealed class NexosDbContextFactory : IDesignTimeDbContextFactory<NexosDbContext>
{
    public NexosDbContext CreateDbContext(string[] args)
    {
        string? connectionString = Environment.GetEnvironmentVariable(
            DependencyInjection.ConnectionStringEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set the {DependencyInjection.ConnectionStringEnvironmentVariable} environment variable before creating or applying migrations.");
        }

        DbContextOptions<NexosDbContext> options = new DbContextOptionsBuilder<NexosDbContext>()
            .UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(NexosDbContext).Assembly.FullName))
            .Options;

        return new NexosDbContext(options);
    }
}
