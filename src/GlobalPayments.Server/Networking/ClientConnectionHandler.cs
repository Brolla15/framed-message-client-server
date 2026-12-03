using System.Net.Sockets;
using GlobalPayments.Protocol;
using GlobalPayments.Server.Messages;
using GlobalPayments.Server.Storage;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Server.Networking;

/// <summary>
/// Serves one client connection from first frame to last. The protocol has no acknowledgement, so the way the
/// connection ends is the answer: a normal close means everything was stored, a reset means something was not.
/// </summary>
public sealed class ClientConnectionHandler(
    ReceivedMessageStore receivedMessageStore,
    IOptions<ServerOptions> serverOptions,
    ILogger<ClientConnectionHandler> logger)
{
    /// <summary>
    /// Reads and stores frames until the client finishes sending. Never throws: a problem with one connection must not
    /// affect other connections or stop the server.
    /// </summary>
    public async Task Serve(TcpClient client, long connectionNumber, CancellationToken serverStopping)
    {
        using var connection = client;
        var clientEndpoint = connection.Client.RemoteEndPoint;
        var idleTimeout = TimeSpan.FromSeconds(serverOptions.Value.IdleTimeoutSeconds);
        using var stopReading = CancellationTokenSource.CreateLinkedTokenSource(serverStopping);
        var storedFrameCount = 0L;

        logger.LogInformation("Connection {ConnectionNumber} opened from {ClientEndpoint}.", connectionNumber, clientEndpoint);
        try
        {
            stopReading.CancelAfter(idleTimeout);
            var stream = connection.GetStream();
            await foreach (var payload in FrameReader.ReadPayloadsUntilEndOfStream(stream, stopReading.Token))
            {
                // Storing is not reading: a slow database must not count as an idle client.
                stopReading.CancelAfter(Timeout.InfiniteTimeSpan);

                var frameNumber = storedFrameCount + 1;
                var origin = new FrameOrigin(connectionNumber, frameNumber);

                // Not cancelled on shutdown, so a message is never half stored.
                await receivedMessageStore.Store(payload, origin);
                storedFrameCount++;

                stopReading.CancelAfter(idleTimeout);
            }

            logger.LogInformation(
                "Connection {ConnectionNumber} finished normally after {StoredFrameCount} messages.",
                connectionNumber,
                storedFrameCount);
        }
        catch (InvalidFrameException invalidFrame)
        {
            logger.LogError(
                "Connection {ConnectionNumber} rejected: {Problem} {StoredFrameCount} earlier messages were stored.",
                connectionNumber,
                invalidFrame.Message,
                storedFrameCount);
            ResetSoTheClientSeesTheFailure(connection);
        }
        catch (MessageStorageException storageFailure)
        {
            logger.LogError(storageFailure, "Connection {ConnectionNumber} aborted: {Problem}", connectionNumber, storageFailure.Message);
            ResetSoTheClientSeesTheFailure(connection);
        }
        catch (OperationCanceledException) when (serverStopping.IsCancellationRequested)
        {
            logger.LogWarning(
                "Connection {ConnectionNumber} aborted because the server is stopping; {StoredFrameCount} messages were stored.",
                connectionNumber,
                storedFrameCount);
            ResetSoTheClientSeesTheFailure(connection);
        }
        catch (OperationCanceledException)
        {
            logger.LogError(
                "Connection {ConnectionNumber} aborted: no data for {IdleTimeoutSeconds} s; {StoredFrameCount} messages were stored.",
                connectionNumber,
                serverOptions.Value.IdleTimeoutSeconds,
                storedFrameCount);
            ResetSoTheClientSeesTheFailure(connection);
        }
        catch (Exception connectionBroken) when (connectionBroken is IOException or SocketException)
        {
            logger.LogWarning(
                "Connection {ConnectionNumber} was broken by the client side: {Problem} {StoredFrameCount} messages were stored.",
                connectionNumber,
                connectionBroken.Message,
                storedFrameCount);
        }
        catch (Exception unexpected)
        {
            logger.LogError(unexpected, "Connection {ConnectionNumber} failed unexpectedly.", connectionNumber);
            ResetSoTheClientSeesTheFailure(connection);
        }
    }

    /// <summary>
    /// Closes with a TCP reset instead of a normal close. The client waits for the close after its last frame, so a reset
    /// is how it learns that not everything was stored, without adding acknowledgement bytes to the protocol.
    /// The socket is closed directly because closing the TcpClient would first shut the connection down normally.
    /// </summary>
    private static void ResetSoTheClientSeesTheFailure(TcpClient connection)
    {
        var socket = connection.Client;
        socket.LingerState = new LingerOption(enable: true, seconds: 0);
        socket.Close();
    }
}
