using GlobalPayments.Server.Messages;

namespace GlobalPayments.Tests.Messages;

public class Iso88592PayloadDecoderTests
{
    [Test]
    public void Decode_CroatianUppercaseLettersInIso88592_GivesTheLetters()
    {
        byte[] uppercaseCroatianLettersInIso88592 = [0xC8, 0xC6, 0xAE, 0xA9, 0xD0];

        var decodedText = Iso88592PayloadDecoder.Decode(uppercaseCroatianLettersInIso88592);

        decodedText.Should().Be("ČĆŽŠĐ");
    }

    [Test]
    public void Decode_CroatianLowercaseLettersInIso88592_GivesTheLetters()
    {
        byte[] lowercaseCroatianLettersInIso88592 = [0xBE, 0xE6, 0xE8, 0xB9, 0xF0];

        var decodedText = Iso88592PayloadDecoder.Decode(lowercaseCroatianLettersInIso88592);

        decodedText.Should().Be("žćčšđ");
    }

    [Test]
    public void Decode_AsciiPayload_GivesTheSameText()
    {
        var asciiPayload = "PAYMENT|12345|100.50|HRK"u8.ToArray();

        var decodedText = Iso88592PayloadDecoder.Decode(asciiPayload);

        decodedText.Should().Be("PAYMENT|12345|100.50|HRK");
    }
}
