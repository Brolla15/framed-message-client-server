using System.Net.Sockets;
using GlobalPayments.Protocol;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Client;

/// <summary>
/// Sends the frames of an input file to the server in file order, each frame exactly as it is in the file.
/// </summary>
public sealed class FramedFileSender(IOptions<ClientOptions> clientOptions, ILogger<FramedFileSender> logger)
{
    private static readonly TimeSpan RetryIntervalWhileWaitingForServer = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Reads the file frame by frame and sends each valid frame. Frames before a malformed one are still sent and
    /// confirmed, then the input error is reported; nothing from the malformed frame onward is sent.
    /// </summary>
    /// <returns>The number of frames sent and confirmed by the server.</returns>
    /// <exception cref="FileNotFoundException">The input file does not exist.</exception>
    /// <exception cref="InvalidFrameException">The input file contains a malformed or truncated frame.</exception>
    /// <exception cref="ServerCommunicationException">The server did not receive or did not store everything.</exception>
    public async Task<int> SendAllFrames()
    {
        var options = clientOptions.Value;
        var timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);

        // Opened before connecting, so a wrong path never reaches the server.
        await using var inputFile = File.OpenRead(options.InputFile);
        var waitForServer = TimeSpan.FromSeconds(options.WaitForServerSeconds);
        using var connection = await ConnectToServerWaitingUntilItListens(options.ServerHost, options.ServerPort, timeout, waitForServer);
        var stream = connection.GetStream();
        var sentFrameCount = 0;

        try
        {
            await foreach (var payload in FrameReader.ReadPayloadsUntilEndOfStream(inputFile))
            {
                var frameNumber = sentFrameCount + 1;
                await SendFrame(stream, payload, frameNumber);
                sentFrameCount++;
            }
        }
        catch (InvalidFrameException)
        {
            logger.LogWarning("Input file is malformed after {SentFrameCount} valid frames; confirming those with the server.", sentFrameCount);
            await FinishSendingAndAwaitServerConfirmation(connection, timeout);
            throw;
        }

        await FinishSendingAndAwaitServerConfirmation(connection, timeout);
        return sentFrameCount;
    }

    /// <summary>
    /// Lets the client be started together with the server, for example from one Visual Studio launch profile: while
    /// nothing listens on the port yet, connecting is retried until <paramref name="waitForServer"/> has passed. Any
    /// other connection failure is reported at once. With a zero wait the first refusal is final.
    /// </summary>
    private async Task<TcpClient> ConnectToServerWaitingUntilItListens(
        string serverHost,
        int serverPort,
        TimeSpan timeout,
        TimeSpan waitForServer)
    {
        var stopWaitingAt = DateTime.UtcNow + waitForServer;
        var hasReportedWaiting = false;

        while (true)
        {
            try
            {
                return await ConnectToServer(serverHost, serverPort, timeout);
            }
            catch (ServerCommunicationException connectFailure) when (IsRefusedBecauseNothingListens(connectFailure))
            {
                var mayKeepWaiting = DateTime.UtcNow < stopWaitingAt;
                if (!mayKeepWaiting)
                    throw;

                if (!hasReportedWaiting)
                {
                    logger.LogInformation("Server is not listening yet; retrying for up to {WaitForServerSeconds} s.", waitForServer.TotalSeconds);
                    hasReportedWaiting = true;
                }

                await Task.Delay(RetryIntervalWhileWaitingForServer);
            }
        }
    }

    /// <summary>
    /// A refusal means the host is there but nothing listens on the port, which is what a server that is still starting
    /// looks like. Other failures, such as an unknown host, will not fix themselves by waiting.
    /// </summary>
    private static bool IsRefusedBecauseNothingListens(ServerCommunicationException connectFailure)
    {
        return connectFailure.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused };
    }

    /// <summary>
    /// Connects within the timeout, so an unreachable host does not hang the client.
    /// </summary>
    private static async Task<TcpClient> ConnectToServer(string serverHost, int serverPort, TimeSpan timeout)
    {
        var connection = new TcpClient();
        using var connectTimeout = new CancellationTokenSource(timeout);
        try
        {
            await connection.ConnectAsync(serverHost, serverPort, connectTimeout.Token);
            return connection;
        }
        catch (SocketException connectFailure)
        {
            connection.Dispose();
            throw new ServerCommunicationException($"Could not connect to {serverHost}:{serverPort}: {connectFailure.Message}", connectFailure);
        }
        catch (OperationCanceledException)
        {
            connection.Dispose();
            throw new ServerCommunicationException($"Could not connect to {serverHost}:{serverPort} within {timeout.TotalSeconds} s.");
        }
    }

    /// <summary>
    /// Sends one frame. A failure here means the server already closed the connection, usually because it rejected an
    /// earlier frame.
    /// </summary>
    private static async Task SendFrame(NetworkStream stream, byte[] payload, int frameNumber)
    {
        try
        {
            await FrameWriter.WriteFrame(stream, payload);
        }
        catch (Exception sendFailure) when (sendFailure is IOException or SocketException)
        {
            throw new ServerCommunicationException($"Sending frame {frameNumber} failed: the server closed the connection.", sendFailure);
        }
    }

    /// <summary>
    /// The protocol has no acknowledgement, so the client tells the server it is done by closing its sending side, then
    /// waits for the server to close too. A normal close means the server stored everything; a reset means it did not.
    /// </summary>
    private static async Task FinishSendingAndAwaitServerConfirmation(TcpClient connection, TimeSpan timeout)
    {
        var stream = connection.GetStream();
        var anyByteFromServer = new byte[1];
        using var confirmationTimeout = new CancellationTokenSource(timeout);
        int receivedByteCount;
        try
        {
            connection.Client.Shutdown(SocketShutdown.Send);
            receivedByteCount = await stream.ReadAsync(anyByteFromServer, confirmationTimeout.Token);
        }
        catch (Exception abort) when (abort is IOException or SocketException)
        {
            throw new ServerCommunicationException(
                "The server aborted the connection: it rejected a frame or could not store a message. See the server log.",
                abort);
        }
        catch (OperationCanceledException)
        {
            throw new ServerCommunicationException($"The server did not confirm within {timeout.TotalSeconds} s that it stored all messages.");
        }

        var serverClosedNormally = receivedByteCount == 0;
        if (!serverClosedNormally)
            throw new ServerCommunicationException("The server sent data, but the protocol defines no messages from server to client.");
    }
}
