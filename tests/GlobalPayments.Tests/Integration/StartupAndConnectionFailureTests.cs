using System.Net;
using System.Net.Sockets;
using GlobalPayments.Client;
using GlobalPayments.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace GlobalPayments.Tests.Integration;

[Category("Integration")]
public class StartupAndConnectionFailureTests
{
    [Test]
    public async Task Client_ServerNotRunning_ExitsWithServerCommunicationFailure()
    {
        var portWithNobodyListening = PortWithNobodyListening();
        var sampleInputPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", "sample-input-ascii.bin");

        var exitCode = await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{portWithNobodyListening}"]);

        exitCode.Should().Be((int)ClientExitCode.ServerCommunicationFailed);
    }

    [Test]
    public async Task Client_StartedBeforeServer_WaitsForIt_AndSendsOnceItListens()
    {
        var portForServer = PortWithNobodyListening();
        var sampleInputPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", "sample-input-hr.bin");
        var clientRun = ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{portForServer}", "--wait-for-server", "30"]);
        // Longer than one refused attempt, which Windows stretches to about 2 s, so the first attempt has surely failed.
        await Task.Delay(TimeSpan.FromSeconds(4));
        clientRun.IsCompleted.Should().BeFalse("the client keeps retrying while nothing listens on the port");

        var outputDirectory = Directory.CreateTempSubdirectory("payments-server-");
        var outputFilePath = Path.Combine(outputDirectory.FullName, "received-messages.txt");
        var builder = ServerApplication.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Server:ListenPort"] = $"{portForServer}",
            ["Server:OutputFile"] = outputFilePath,
            ["ConnectionStrings:Payments"] = PostgreSqlForIntegrationTests.ConnectionStringToNewDatabase(),
            ["Logging:LogLevel:Default"] = "Warning",
        });
        using var host = builder.Build();
        await host.StartAsync();

        var exitCode = await clientRun;

        exitCode.Should().Be((int)ClientExitCode.Success);
        var output = await File.ReadAllTextAsync(outputFilePath);
        output.Should().Be("UPLATA|ČĆŽŠĐ|100.50|HRK\nSTORNO|žćčšđ|42.00|EUR\nKRAJ\n");
        await host.StopAsync();
        outputDirectory.Delete(recursive: true);
    }

    [Test]
    public async Task Client_InputFileMissing_ExitsWithInvalidConfiguration()
    {
        var missingInputPath = Path.Combine(TestContext.CurrentContext.WorkDirectory, "does-not-exist.bin");

        var exitCode = await ClientApplication.Run(["--input", missingInputPath, "--host", "127.0.0.1", "--port", "5000"]);

        exitCode.Should().Be((int)ClientExitCode.InvalidConfiguration);
    }

    [Test]
    public async Task Client_NoInputFileConfigured_ExitsWithInvalidConfiguration()
    {
        var exitCode = await ClientApplication.Run(["--input", "", "--host", "127.0.0.1", "--port", "5000"]);

        exitCode.Should().Be((int)ClientExitCode.InvalidConfiguration);
    }

    [Test]
    public async Task Server_DatabaseUnreachable_FailsToStart_AndDoesNotOpenItsPort()
    {
        var portForServer = PortWithNobodyListening();
        var portWithNoDatabase = PortWithNobodyListening();
        var outputDirectory = Directory.CreateTempSubdirectory("payments-server-");
        var builder = ServerApplication.CreateBuilder([]);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Server:ListenPort"] = $"{portForServer}",
            ["Server:OutputFile"] = Path.Combine(outputDirectory.FullName, "received-messages.txt"),
            ["ConnectionStrings:Payments"] = $"Host=127.0.0.1;Port={portWithNoDatabase};Database=payments;Username=payments;Timeout=2",
            ["Logging:LogLevel:Default"] = "None",
        });
        using var host = builder.Build();

        var exitCode = await ServerApplication.Run(host);

        exitCode.Should().NotBe(0);
        using var client = new TcpClient();
        var connecting = async () => await client.ConnectAsync(IPAddress.Loopback, portForServer);
        await connecting.Should().ThrowAsync<SocketException>();
        outputDirectory.Delete(recursive: true);
    }

    /// <summary>
    /// Asks the operating system for a free port and releases it again, so nothing listens on it.
    /// </summary>
    private static int PortWithNobodyListening()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var freePort = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return freePort;
    }
}
