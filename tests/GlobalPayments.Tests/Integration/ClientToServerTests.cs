using System.Net;
using System.Net.Sockets;
using System.Text;
using GlobalPayments.Client;
using GlobalPayments.Protocol;

namespace GlobalPayments.Tests.Integration;

[Category("Integration")]
public class ClientToServerTests
{
    private RunningPaymentsServer server = null!;

    [SetUp]
    public async Task StartServerWithEmptyDatabase()
    {
        var paymentsConnectionString = PostgreSqlForIntegrationTests.ConnectionStringToNewDatabase();
        server = await RunningPaymentsServer.Start(paymentsConnectionString);
    }

    [TearDown]
    public async Task StopServer()
    {
        await server.DisposeAsync();
    }

    [Test]
    public async Task AsciiSample_ClientSendsFile_ServerWritesExpectedOutputFileByteForByte()
    {
        var sampleInputPath = SamplePath("sample-input-ascii.bin");

        var exitCode = await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        exitCode.Should().Be((int)ClientExitCode.Success);
        var expectedOutput = await File.ReadAllBytesAsync(SamplePath("expected-output-ascii.txt"));
        var actualOutput = await File.ReadAllBytesAsync(server.OutputFilePath);
        actualOutput.Should().Equal(expectedOutput);
    }

    [Test]
    public async Task AsciiSample_ClientSendsFile_ServerStoresBothTransactionsSplitIntoColumns()
    {
        var sampleInputPath = SamplePath("sample-input-ascii.bin");

        await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Should().HaveCount(2);
        var payment = storedTransactions[0];
        payment.TransactionType.Should().Be("PAYMENT");
        payment.TransactionId.Should().Be("12345");
        payment.Amount.Should().Be(100.50m);
        payment.Currency.Should().Be("HRK");
        var refund = storedTransactions[1];
        refund.TransactionType.Should().Be("REFUND");
        refund.TransactionId.Should().Be("98765");
        refund.Amount.Should().Be(42.00m);
        refund.Currency.Should().Be("EUR");
    }

    [Test]
    public async Task CroatianSample_ClientSendsFile_ServerWritesCroatianLettersAsUtf8()
    {
        var sampleInputPath = SamplePath("sample-input-hr.bin");

        var exitCode = await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        exitCode.Should().Be((int)ClientExitCode.Success);
        var expectedOutput = await File.ReadAllBytesAsync(SamplePath("expected-output-hr.txt"));
        var actualOutput = await File.ReadAllBytesAsync(server.OutputFilePath);
        actualOutput.Should().Equal(expectedOutput);
    }

    [Test]
    public async Task CroatianSample_ClientSendsFile_ServerStoresCroatianLettersAndExactAmountsInDatabase()
    {
        var sampleInputPath = SamplePath("sample-input-hr.bin");

        await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Should().HaveCount(2);
        var uplata = storedTransactions[0];
        uplata.TransactionType.Should().Be("UPLATA");
        uplata.TransactionId.Should().Be("ČĆŽŠĐ");
        uplata.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be("100.50");
        uplata.Currency.Should().Be("HRK");
        var storno = storedTransactions[1];
        storno.TransactionType.Should().Be("STORNO");
        storno.TransactionId.Should().Be("žćčšđ");
        storno.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be("42.00");
        storno.Currency.Should().Be("EUR");
    }

    [Test]
    public async Task TruncatedInputFile_ClientReportsInvalidInput_AndMessagesBeforeTheBrokenFrameAreStored()
    {
        var asciiSample = await File.ReadAllBytesAsync(SamplePath("sample-input-ascii.bin"));
        var sampleWithLastByteMissing = asciiSample[..^1];
        var truncatedInputPath = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"truncated-{Guid.NewGuid():N}.bin");
        await File.WriteAllBytesAsync(truncatedInputPath, sampleWithLastByteMissing);

        var exitCode = await ClientApplication.Run(["--input", truncatedInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        exitCode.Should().Be((int)ClientExitCode.InvalidInputFile);
        var output = await File.ReadAllTextAsync(server.OutputFilePath);
        output.Should().Be("PAYMENT|12345|100.50|HRK\nREFUND|98765|42.00|EUR\n");
        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Should().HaveCount(2);
        File.Delete(truncatedInputPath);
    }

    [TestCase(new byte[] { 0x00, 0x00 }, TestName = "ZeroLengthFrame_ServerResetsTheConnection")]
    [TestCase(new byte[] { 0x10, 0x01 }, TestName = "FrameLongerThan4096Bytes_ServerResetsTheConnection")]
    [TestCase(new byte[] { 0x00, 0x05, 0x45, 0x4E }, TestName = "TruncatedPayload_ServerResetsTheConnection")]
    [TestCase(new byte[] { 0x00 }, TestName = "TruncatedHeader_ServerResetsTheConnection")]
    public async Task InvalidFrame_ServerResetsTheConnection(byte[] invalidFrame)
    {
        using var rawClient = new TcpClient();
        await rawClient.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = rawClient.GetStream();
        await stream.WriteAsync(invalidFrame);
        rawClient.Client.Shutdown(SocketShutdown.Send);

        var awaitingServerClose = async () => await stream.ReadAsync(new byte[1]);

        await awaitingServerClose.Should().ThrowAsync<IOException>();
    }

    [Test]
    public async Task InvalidFrame_FromOneClient_DoesNotStopTheServerFromServingTheNextClient()
    {
        using var rawClient = new TcpClient();
        await rawClient.ConnectAsync(IPAddress.Loopback, server.Port);
        byte[] zeroLengthFrame = [0x00, 0x00];
        await rawClient.GetStream().WriteAsync(zeroLengthFrame);
        var awaitingServerClose = async () => await rawClient.GetStream().ReadAsync(new byte[1]);
        await awaitingServerClose.Should().ThrowAsync<IOException>();
        var sampleInputPath = SamplePath("sample-input-ascii.bin");

        var nextClientExitCode = await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        nextClientExitCode.Should().Be((int)ClientExitCode.Success);
        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Should().HaveCount(2);
    }

    [Test]
    public async Task FramesArrivingOneByteAtATime_AreReassembledIntoTheSameMessages()
    {
        var croatianSample = await File.ReadAllBytesAsync(SamplePath("sample-input-hr.bin"));
        using var rawClient = new TcpClient { NoDelay = true };
        await rawClient.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = rawClient.GetStream();

        foreach (var sampleByte in croatianSample)
        {
            await stream.WriteAsync(new[] { sampleByte });
            await Task.Delay(TimeSpan.FromMilliseconds(2));
        }
        rawClient.Client.Shutdown(SocketShutdown.Send);
        var bytesFromServer = await stream.ReadAsync(new byte[1]);

        bytesFromServer.Should().Be(0, "the server closes normally after storing everything");
        var output = await File.ReadAllTextAsync(server.OutputFilePath);
        output.Should().Be("UPLATA|ČĆŽŠĐ|100.50|HRK\nSTORNO|žćčšđ|42.00|EUR\nKRAJ\n");
    }

    [Test]
    public async Task ThreeFramesArrivingInOneWrite_AreSplitIntoThreeMessages()
    {
        var asciiSample = await File.ReadAllBytesAsync(SamplePath("sample-input-ascii.bin"));
        using var rawClient = new TcpClient();
        await rawClient.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = rawClient.GetStream();

        await stream.WriteAsync(asciiSample);
        rawClient.Client.Shutdown(SocketShutdown.Send);
        var bytesFromServer = await stream.ReadAsync(new byte[1]);

        bytesFromServer.Should().Be(0, "the server closes normally after storing everything");
        var output = await File.ReadAllTextAsync(server.OutputFilePath);
        output.Should().Be("PAYMENT|12345|100.50|HRK\nREFUND|98765|42.00|EUR\nEND\n");
    }

    [Test]
    public async Task MessageThatIsNotATransaction_IsWrittenToFileButNotToDatabase_AndLaterMessagesAreStillStored()
    {
        using var rawClient = new TcpClient();
        await rawClient.ConnectAsync(IPAddress.Loopback, server.Port);
        var stream = rawClient.GetStream();

        await FrameWriter.WriteFrame(stream, Encoding.ASCII.GetBytes("PAYMENT|12345|100.50|HRK"));
        await FrameWriter.WriteFrame(stream, Encoding.ASCII.GetBytes("PAYMENT|12346|not-an-amount|HRK"));
        await FrameWriter.WriteFrame(stream, Encoding.ASCII.GetBytes("REFUND|98765|42.00|EUR"));
        rawClient.Client.Shutdown(SocketShutdown.Send);
        var bytesFromServer = await stream.ReadAsync(new byte[1]);

        bytesFromServer.Should().Be(0, "a malformed transaction is a valid frame, so the connection ends normally");
        var output = await File.ReadAllTextAsync(server.OutputFilePath);
        output.Should().Be("PAYMENT|12345|100.50|HRK\nPAYMENT|12346|not-an-amount|HRK\nREFUND|98765|42.00|EUR\n");
        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Select(transaction => transaction.TransactionId).Should().Equal("12345", "98765");
    }

    [Test]
    public async Task TwoClientsSendingAtTheSameTime_EachKeepsItsOrder_AndNoLineIsMixed()
    {
        using var firstTerminal = new TcpClient();
        using var secondTerminal = new TcpClient();
        await firstTerminal.ConnectAsync(IPAddress.Loopback, server.Port);
        await secondTerminal.ConnectAsync(IPAddress.Loopback, server.Port);
        var firstTerminalStream = firstTerminal.GetStream();
        var secondTerminalStream = secondTerminal.GetStream();

        await FrameWriter.WriteFrame(firstTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|A1|1.00|EUR"));
        await FrameWriter.WriteFrame(secondTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|B1|2.00|EUR"));
        await FrameWriter.WriteFrame(firstTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|A2|1.00|EUR"));
        await FrameWriter.WriteFrame(secondTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|B2|2.00|EUR"));
        await FrameWriter.WriteFrame(firstTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|A3|1.00|EUR"));
        await FrameWriter.WriteFrame(secondTerminalStream, Encoding.ASCII.GetBytes("PAYMENT|B3|2.00|EUR"));
        firstTerminal.Client.Shutdown(SocketShutdown.Send);
        secondTerminal.Client.Shutdown(SocketShutdown.Send);
        var bytesFromServerToFirstTerminal = await firstTerminalStream.ReadAsync(new byte[1]);
        var bytesFromServerToSecondTerminal = await secondTerminalStream.ReadAsync(new byte[1]);

        bytesFromServerToFirstTerminal.Should().Be(0, "the server closes normally after storing everything");
        bytesFromServerToSecondTerminal.Should().Be(0, "the server closes normally after storing everything");
        var outputLines = await File.ReadAllLinesAsync(server.OutputFilePath);
        outputLines.Should().HaveCount(6);
        outputLines.Where(line => line.Contains("|A")).Should().Equal("PAYMENT|A1|1.00|EUR", "PAYMENT|A2|1.00|EUR", "PAYMENT|A3|1.00|EUR");
        outputLines.Where(line => line.Contains("|B")).Should().Equal("PAYMENT|B1|2.00|EUR", "PAYMENT|B2|2.00|EUR", "PAYMENT|B3|2.00|EUR");
        var storedTransactions = await server.ReadStoredTransactionsInReceiveOrder();
        storedTransactions.Should().HaveCount(6);
    }

    [Test]
    public async Task DatabaseLostWhileServerRuns_ClientReportsServerFailure_AndServerKeepsListening()
    {
        await using (var paymentsDb = server.OpenPaymentsDatabase())
        {
            await paymentsDb.Database.EnsureDeletedAsync();
        }
        var sampleInputPath = SamplePath("sample-input-ascii.bin");

        var exitCode = await ClientApplication.Run(["--input", sampleInputPath, "--host", "127.0.0.1", "--port", $"{server.Port}"]);

        exitCode.Should().Be((int)ClientExitCode.ServerCommunicationFailed);
        using var nextConnection = new TcpClient();
        var connectingAgain = async () => await nextConnection.ConnectAsync(IPAddress.Loopback, server.Port);
        await connectingAgain.Should().NotThrowAsync();
    }

    /// <summary>
    /// Locates a sample shipped with the tests.
    /// </summary>
    private static string SamplePath(string sampleFileName)
    {
        return Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", sampleFileName);
    }
}
