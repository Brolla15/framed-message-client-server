using Npgsql;
using Testcontainers.PostgreSql;

namespace GlobalPayments.Tests.Integration;

/// <summary>
/// One PostgreSQL container for all integration tests; each test gets its own database in it, so tests cannot see each
/// other's rows. Starting a container per test would add seconds to every test.
/// </summary>
[SetUpFixture]
public class PostgreSqlForIntegrationTests
{
    private static PostgreSqlContainer postgreSqlContainer = null!;

    /// <summary>
    /// Starts the same PostgreSQL version that compose.yaml runs.
    /// </summary>
    [OneTimeSetUp]
    public async Task StartPostgreSql()
    {
        postgreSqlContainer = new PostgreSqlBuilder("postgres:18").Build();
        await postgreSqlContainer.StartAsync();
    }

    /// <summary>
    /// Removes the container and all test databases with it.
    /// </summary>
    [OneTimeTearDown]
    public async Task StopPostgreSql()
    {
        await postgreSqlContainer.DisposeAsync();
    }

    /// <summary>
    /// A connection string to a database that does not exist yet; the server creates it when it applies migrations.
    /// </summary>
    public static string ConnectionStringToNewDatabase()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(postgreSqlContainer.GetConnectionString())
        {
            Database = $"payments_test_{Guid.NewGuid():N}",
        };
        return connectionString.ConnectionString;
    }
}
