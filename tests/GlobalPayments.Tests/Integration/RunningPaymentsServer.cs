using GlobalPayments.Server;
using GlobalPayments.Server.Networking;
using GlobalPayments.Server.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GlobalPayments.Tests.Integration;

/// <summary>
/// The real server, built by the same code as the executable, listening on a free port with its own output folder and
/// database.
/// </summary>
internal sealed class RunningPaymentsServer : IAsyncDisposable
{
    private readonly IHost host;
    private readonly DirectoryInfo outputDirectory;

    private RunningPaymentsServer(IHost host, DirectoryInfo outputDirectory, string paymentsConnectionString, int port)
    {
        this.host = host;
        this.outputDirectory = outputDirectory;
        PaymentsConnectionString = paymentsConnectionString;
        Port = port;
    }

    public int Port { get; }

    public string PaymentsConnectionString { get; }

    public string OutputFilePath => Path.Combine(outputDirectory.FullName, "received-messages.txt");

    /// <summary>
    /// Starts the server and returns once it listens, which is after the database migrations were applied.
    /// </summary>
    public static async Task<RunningPaymentsServer> Start(string paymentsConnectionString)
    {
        var outputDirectory = Directory.CreateTempSubdirectory("payments-server-");
        var builder = ServerApplication.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Server:ListenAddress"] = "127.0.0.1",
            ["Server:ListenPort"] = "0",
            ["Server:OutputFile"] = Path.Combine(outputDirectory.FullName, "received-messages.txt"),
            ["Server:IdleTimeoutSeconds"] = "30",
            ["ConnectionStrings:Payments"] = paymentsConnectionString,
            ["Logging:LogLevel:Default"] = "Warning",
        });
        var host = builder.Build();
        await host.StartAsync();

        var port = host.Services.GetRequiredService<TcpFrameServer>().ListeningPort;
        return new RunningPaymentsServer(host, outputDirectory, paymentsConnectionString, port);
    }

    /// <summary>
    /// Reads what the server stored, in the order it stored it.
    /// </summary>
    public async Task<List<ReceivedTransaction>> ReadStoredTransactionsInReceiveOrder()
    {
        await using var paymentsDb = OpenPaymentsDatabase();
        return await paymentsDb.ReceivedTransactions.OrderBy(transaction => transaction.Id).ToListAsync();
    }

    /// <summary>
    /// Gives tests direct access to the server's database, for example to make it fail.
    /// </summary>
    public PaymentsDbContext OpenPaymentsDatabase()
    {
        var options = new DbContextOptionsBuilder<PaymentsDbContext>().UseNpgsql(PaymentsConnectionString).Options;
        return new PaymentsDbContext(options);
    }

    /// <summary>
    /// Stops the server and deletes its output folder.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await host.StopAsync();
        host.Dispose();
        outputDirectory.Delete(recursive: true);
    }
}
