using Microsoft.EntityFrameworkCore;

namespace GlobalPayments.Server.Persistence;

/// <summary>
/// Brings the database schema up to date before the TCP port opens, so the server never accepts messages it cannot
/// store. Registered before the TCP server because hosted services start in registration order.
/// </summary>
public sealed class PaymentsDatabaseMigrationService(
    IDbContextFactory<PaymentsDbContext> paymentsDbContextFactory,
    ILogger<PaymentsDatabaseMigrationService> logger) : IHostedService
{
    /// <summary>
    /// Creates the database if needed and applies pending migrations. A failure stops the server from starting.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var paymentsDb = await paymentsDbContextFactory.CreateDbContextAsync(cancellationToken);
        logger.LogInformation("Applying database migrations.");
        await paymentsDb.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Database is up to date.");
    }

    /// <summary>
    /// Nothing to release; migration is a one-off step at startup.
    /// </summary>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
