using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Server.Networking;

/// <summary>
/// Listens on the configured TCP port and serves each client on its own task, so one slow client does not block others.
/// </summary>
public sealed class TcpFrameServer(
    ClientConnectionHandler clientConnectionHandler,
    IOptions<ServerOptions> serverOptions,
    ILogger<TcpFrameServer> logger) : BackgroundService
{
    private TcpListener? listener;

    /// <summary>
    /// The port actually listened on; differs from the configured one when port 0 was configured.
    /// </summary>
    public int ListeningPort => ((IPEndPoint)Listener.LocalEndpoint).Port;

    private TcpListener Listener => listener ?? throw new InvalidOperationException("The server has not been started.");

    /// <summary>
    /// Opens the port before the host reports that it has started, so callers can connect as soon as start returns.
    /// </summary>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        var listenAddress = IPAddress.Parse(serverOptions.Value.ListenAddress);
        listener = new TcpListener(listenAddress, serverOptions.Value.ListenPort);
        listener.Start();
        logger.LogInformation("Listening for framed messages on {ListenEndpoint}.", listener.LocalEndpoint);

        await base.StartAsync(cancellationToken);
    }

    /// <summary>
    /// Accepts connections until the server stops, then waits for open connections to finish their current message.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var openConnections = new List<Task>();
        var connectionNumber = 0L;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await Listener.AcceptTcpClientAsync(stoppingToken);
                connectionNumber++;
                openConnections.RemoveAll(connection => connection.IsCompleted);
                var connection = clientConnectionHandler.Serve(client, connectionNumber, stoppingToken);
                openConnections.Add(connection);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Stopping; no new connections are accepted.");
        }
        finally
        {
            Listener.Stop();
            await Task.WhenAll(openConnections);
        }
    }
}
