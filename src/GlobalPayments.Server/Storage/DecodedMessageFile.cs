using System.Text;
using Microsoft.Extensions.Options;

namespace GlobalPayments.Server.Storage;

/// <summary>
/// The UTF-8 output file with one decoded message per line, appended in the order messages were received.
/// </summary>
public sealed class DecodedMessageFile
{
    // A byte order mark would put three invisible bytes in front of the first message.
    private static readonly Encoding Utf8WithoutByteOrderMark = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Resolves the configured path once and creates its folder, so a wrong path fails at startup instead of at the
    /// first message.
    /// </summary>
    public DecodedMessageFile(IOptions<ServerOptions> serverOptions)
    {
        FullPath = Path.GetFullPath(serverOptions.Value.OutputFile);
        var outputDirectory = Path.GetDirectoryName(FullPath)!;
        Directory.CreateDirectory(outputDirectory);
    }

    public string FullPath { get; }

    /// <summary>
    /// Appends the message as one line ending in "\n" on every platform. Line breaks inside a payload are written as
    /// the visible text "\r" and "\n", so one message can never spread over several lines.
    /// </summary>
    public async Task AppendMessageLine(string decodedMessage)
    {
        var messageOnOneLine = decodedMessage.Replace("\r", @"\r").Replace("\n", @"\n");
        var line = messageOnOneLine + "\n";
        await File.AppendAllTextAsync(FullPath, line, Utf8WithoutByteOrderMark);
    }
}
