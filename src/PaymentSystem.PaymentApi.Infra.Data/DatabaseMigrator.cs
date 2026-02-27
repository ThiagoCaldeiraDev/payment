using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentSystem.PaymentApi.Infra.Data.Context;

namespace PaymentSystem.PaymentApi.Infra.Data;

public static class DatabaseMigrator
{
    public static async Task ApplyMigrationsAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;

        var logger = services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("MigrationRunner");

        var configuration = services.GetRequiredService<IConfiguration>();
        var environment = services.GetRequiredService<IHostEnvironment>();

        var allowProdMigrations = configuration.GetValue<bool>(
            "Database:MigrateOnStartup",
            false
        );

        if (environment.IsProduction() && !allowProdMigrations)
        {
            logger.LogInformation(
                "Skipping migrations in Production. Enable with Database:MigrateOnStartup=true."
            );
            return;
        }

        var context = services.GetRequiredService<AppDbContext>();

        if (context.Database.ProviderName?.Contains("InMemory", StringComparison.OrdinalIgnoreCase) == true)
        {
            logger.LogInformation("In-memory database detected. Skipping migrations.");
            return;
        }

        try
        {
            var pending = await context.Database.GetPendingMigrationsAsync();
            var pendingList = pending.ToList();

            if (pendingList.Count == 0)
            {
                logger.LogInformation("No pending migrations detected.");
                return;
            }

            logger.LogInformation(
                "Applying {Count} pending migration(s)...",
                pendingList.Count
            );

            await context.Database.MigrateAsync();

            logger.LogInformation("Migrations applied successfully.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to apply migrations on startup.");
            throw new InvalidOperationException("Failed to apply database migrations on startup.", ex);
        }
    }
}
