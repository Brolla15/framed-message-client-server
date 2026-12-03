using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GlobalPayments.Server.Persistence;

/// <summary>
/// Lets "dotnet ef migrations add" and "migrations script" build the model without starting the server, a running
/// database or a password.
/// </summary>
public sealed class PaymentsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PaymentsDbContext>
{
    /// <summary>
    /// Creates a context that is only used to read the model; it never connects.
    /// </summary>
    public PaymentsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseNpgsql("Host=localhost;Database=payments")
            .Options;
        return new PaymentsDbContext(options);
    }
}
