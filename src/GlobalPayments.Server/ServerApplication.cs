using GlobalPayments.Server.Networking;
using GlobalPayments.Server.Persistence;
using GlobalPayments.Server.Storage;
using Microsoft.EntityFrameworkCore;

namespace GlobalPayments.Server;

/// <summary>
/// Builds and runs the server. Kept out of Program.cs so the integration tests start exactly the same server.
/// </summary>
public static class ServerApplication
{
    public const string PaymentsConnectionStringName = "Payments";

    private static readonly Dictionary<string, string> ShortCommandLineSwitches = new()
    {
        ["--address"] = "Server:ListenAddress",
        ["--port"] = "Server:ListenPort",
        ["--output"] = "Server:OutputFile",
    };

    /// <summary>
    /// Wires configuration and services. Settings come from appsettings.json, user secrets (Development), environment
    /// variables and the command line, later sources winning.
    /// </summary>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        var builderSettings = new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        };
        var builder = Host.CreateApplicationBuilder(builderSettings);
        builder.Configuration.AddCommandLine(args, ShortCommandLineSwitches);

        builder.Services
            .AddOptions<ServerOptions>()
            .BindConfiguration(ServerOptions.SectionName)
            .Validate(options => System.Net.IPAddress.TryParse(options.ListenAddress, out _), "Server:ListenAddress must be an IP address.")
            .Validate(options => options.ListenPort is >= 0 and <= 65535, "Server:ListenPort must be between 0 and 65535.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.OutputFile), "Server:OutputFile must be set.")
            .Validate(options => options.IdleTimeoutSeconds > 0, "Server:IdleTimeoutSeconds must be greater than 0.")
            .ValidateOnStart();

        builder.Services.AddDbContextFactory<PaymentsDbContext>((services, dbOptions) =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var paymentsConnectionString = configuration.GetConnectionString(PaymentsConnectionStringName);
            if (string.IsNullOrWhiteSpace(paymentsConnectionString))
                throw new InvalidOperationException($"Connection string 'ConnectionStrings:{PaymentsConnectionStringName}' is not configured.");

            dbOptions.UseNpgsql(paymentsConnectionString);
        });

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<DecodedMessageFile>();
        builder.Services.AddSingleton<ReceivedMessageStore>();
        builder.Services.AddSingleton<ClientConnectionHandler>();
        builder.Services.AddSingleton<TcpFrameServer>();

        // Order matters: hosted services start one after another, and the port must not open before the schema exists.
        builder.Services.AddHostedService<PaymentsDatabaseMigrationService>();
        builder.Services.AddHostedService(services => services.GetRequiredService<TcpFrameServer>());

        return builder;
    }

    /// <summary>
    /// Runs until stopped and turns a failed start (bad settings, unreachable database, port in use) into a logged error
    /// and a non-zero exit code instead of an unhandled exception.
    /// </summary>
    public static async Task<int> Run(IHost host)
    {
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ServerApplication));
        try
        {
            var decodedMessageFile = host.Services.GetRequiredService<DecodedMessageFile>();
            logger.LogInformation("Writing decoded messages to {OutputFile}.", decodedMessageFile.FullPath);

            // Not RunAsync: it disposes the host, and with it the logger needed to report a failed start.
            await host.StartAsync();
            await host.WaitForShutdownAsync();
            return 0;
        }
        catch (Exception startOrRunFailure)
        {
            logger.LogCritical("Server stopped: {Problem}", startOrRunFailure.Message);
            return 1;
        }
    }
}
