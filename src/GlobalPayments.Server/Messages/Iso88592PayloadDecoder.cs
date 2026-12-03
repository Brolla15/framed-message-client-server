using System.Text;

namespace GlobalPayments.Server.Messages;

/// <summary>
/// Turns received payload bytes into text. Payloads are ISO-8859-2 by contract; Croatian letters such as Č and Đ do
/// not exist in Latin-1 or ASCII, so no other decoder gives the right characters.
/// </summary>
public static class Iso88592PayloadDecoder
{
    private static readonly Encoding Iso88592;

    /// <summary>
    /// .NET ships ISO-8859-2 only through the code pages provider, which has to be registered before first use.
    /// </summary>
    static Iso88592PayloadDecoder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Iso88592 = Encoding.GetEncoding("iso-8859-2");
    }

    /// <summary>
    /// Decodes one payload. ISO-8859-2 assigns a character to every byte value, so decoding itself never fails; text
    /// that was encoded differently cannot be detected here.
    /// </summary>
    public static string Decode(byte[] payload)
    {
        return Iso88592.GetString(payload);
    }
}
