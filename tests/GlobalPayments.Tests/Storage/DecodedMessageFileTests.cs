using GlobalPayments.Server;
using GlobalPayments.Server.Storage;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Tests.Storage;

public class DecodedMessageFileTests
{
    private DirectoryInfo outputDirectory = null!;

    [SetUp]
    public void CreateEmptyOutputDirectory()
    {
        outputDirectory = Directory.CreateTempSubdirectory("decoded-message-file-");
    }

    [TearDown]
    public void DeleteOutputDirectory()
    {
        outputDirectory.Delete(recursive: true);
    }

    [Test]
    public async Task AppendMessageLine_CroatianMessage_IsWrittenAsUtf8WithoutByteOrderMarkAndEndsWithLineFeed()
    {
        var outputFilePath = Path.Combine(outputDirectory.FullName, "received-messages.txt");
        var serverOptions = Options.Create(new ServerOptions { OutputFile = outputFilePath });
        var decodedMessageFile = new DecodedMessageFile(serverOptions);

        await decodedMessageFile.AppendMessageLine("Č");

        byte[] letterCInUtf8ThenLineFeed = [0xC4, 0x8C, 0x0A];
        var writtenBytes = await File.ReadAllBytesAsync(outputFilePath);
        writtenBytes.Should().Equal(letterCInUtf8ThenLineFeed);
    }

    [Test]
    public async Task AppendMessageLine_TwoMessages_AreAppendedInOrderOnePerLine()
    {
        var outputFilePath = Path.Combine(outputDirectory.FullName, "received-messages.txt");
        var serverOptions = Options.Create(new ServerOptions { OutputFile = outputFilePath });
        var decodedMessageFile = new DecodedMessageFile(serverOptions);

        await decodedMessageFile.AppendMessageLine("PAYMENT|12345|100.50|HRK");
        await decodedMessageFile.AppendMessageLine("END");

        var writtenText = await File.ReadAllTextAsync(outputFilePath);
        writtenText.Should().Be("PAYMENT|12345|100.50|HRK\nEND\n");
    }

    [Test]
    public async Task AppendMessageLine_LineBreaksInsideMessage_AreWrittenAsVisibleEscapesSoTheMessageStaysOnOneLine()
    {
        var outputFilePath = Path.Combine(outputDirectory.FullName, "received-messages.txt");
        var serverOptions = Options.Create(new ServerOptions { OutputFile = outputFilePath });
        var decodedMessageFile = new DecodedMessageFile(serverOptions);

        await decodedMessageFile.AppendMessageLine("PAYMENT|12345\r\n|100.50|HRK");

        var writtenText = await File.ReadAllTextAsync(outputFilePath);
        writtenText.Should().Be("PAYMENT|12345\\r\\n|100.50|HRK\n");
    }

    [Test]
    public void Constructor_OutputFileInMissingFolder_CreatesTheFolder()
    {
        var outputFilePath = Path.Combine(outputDirectory.FullName, "not-yet-created", "received-messages.txt");
        var serverOptions = Options.Create(new ServerOptions { OutputFile = outputFilePath });

        _ = new DecodedMessageFile(serverOptions);

        Directory.Exists(Path.Combine(outputDirectory.FullName, "not-yet-created")).Should().BeTrue();
    }
}
