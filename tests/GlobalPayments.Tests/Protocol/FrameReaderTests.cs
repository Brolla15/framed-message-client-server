using System.Text;
using GlobalPayments.Protocol;

namespace GlobalPayments.Tests.Protocol;

public class FrameReaderTests
{
    private static readonly byte[] FrameWithEndMessage = [0x00, 0x03, 0x45, 0x4E, 0x44];

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_AsciiSampleInput_DeliversThreePayloadsInFileOrder()
    {
        var sampleFilePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", "sample-input-ascii.bin");
        await using var sampleFile = File.OpenRead(sampleFilePath);

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(sampleFile).ToListAsync();

        payloads.Should().HaveCount(3);
        Encoding.ASCII.GetString(payloads[0]).Should().Be("PAYMENT|12345|100.50|HRK");
        Encoding.ASCII.GetString(payloads[1]).Should().Be("REFUND|98765|42.00|EUR");
        Encoding.ASCII.GetString(payloads[2]).Should().Be("END");
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_OneBytePerRead_DeliversTheSamePayloads()
    {
        var sampleFilePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "samples", "sample-input-ascii.bin");
        var sampleBytes = await File.ReadAllBytesAsync(sampleFilePath);
        var fragmentedStream = new OneBytePerReadStream(sampleBytes);

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(fragmentedStream).ToListAsync();

        payloads.Should().HaveCount(3);
        Encoding.ASCII.GetString(payloads[0]).Should().Be("PAYMENT|12345|100.50|HRK");
        Encoding.ASCII.GetString(payloads[1]).Should().Be("REFUND|98765|42.00|EUR");
        Encoding.ASCII.GetString(payloads[2]).Should().Be("END");
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_EmptyStream_DeliversNothingAndDoesNotFail()
    {
        var emptyStream = new MemoryStream();

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(emptyStream).ToListAsync();

        payloads.Should().BeEmpty();
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_ShortestAllowedPayload_IsDelivered()
    {
        byte[] shortestAllowedFrame = [0x00, 0x01, 0x41];
        var stream = new MemoryStream(shortestAllowedFrame);

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(stream).ToListAsync();

        payloads.Should().ContainSingle().Which.Should().Equal(0x41);
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_LongestAllowedPayload_IsDelivered()
    {
        byte[] headerAnnouncing4096Bytes = [0x10, 0x00];
        var longestAllowedPayload = Enumerable.Repeat((byte)0x41, 4096).ToArray();
        byte[] longestAllowedFrame = [.. headerAnnouncing4096Bytes, .. longestAllowedPayload];
        var stream = new MemoryStream(longestAllowedFrame);

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(stream).ToListAsync();

        payloads.Should().ContainSingle().Which.Should().Equal(longestAllowedPayload);
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_HeaderBytes0100_Mean256Bytes_BecauseTheMostSignificantByteComesFirst()
    {
        byte[] header = [0x01, 0x00];
        var payloadOf256Bytes = Enumerable.Repeat((byte)0x41, 256).ToArray();
        byte[] frame = [.. header, .. payloadOf256Bytes];
        var stream = new MemoryStream(frame);

        var payloads = await FrameReader.ReadPayloadsUntilEndOfStream(stream).ToListAsync();

        payloads.Should().ContainSingle().Which.Should().Equal(payloadOf256Bytes);
    }

    [TestCase(new byte[] { 0x00 }, InvalidFrameReason.TruncatedHeader, TestName = "ReadPayloadsUntilEndOfStream_OnlyHalfOfHeader_FailsAsTruncatedHeader")]
    [TestCase(new byte[] { 0x00, 0x03 }, InvalidFrameReason.TruncatedPayload, TestName = "ReadPayloadsUntilEndOfStream_HeaderWithoutPayload_FailsAsTruncatedPayload")]
    [TestCase(new byte[] { 0x00, 0x03, 0x45, 0x4E }, InvalidFrameReason.TruncatedPayload, TestName = "ReadPayloadsUntilEndOfStream_PayloadOneByteShort_FailsAsTruncatedPayload")]
    [TestCase(new byte[] { 0x00, 0x00 }, InvalidFrameReason.ZeroLengthPayload, TestName = "ReadPayloadsUntilEndOfStream_LengthZero_FailsAsZeroLengthPayload")]
    [TestCase(new byte[] { 0x10, 0x01 }, InvalidFrameReason.PayloadTooLong, TestName = "ReadPayloadsUntilEndOfStream_Length4097_FailsAsPayloadTooLong")]
    [TestCase(new byte[] { 0xFF, 0xFF }, InvalidFrameReason.PayloadTooLong, TestName = "ReadPayloadsUntilEndOfStream_Length65535_FailsAsPayloadTooLong")]
    public async Task ReadPayloadsUntilEndOfStream_InvalidFrame_FailsWithReason(byte[] invalidFrame, InvalidFrameReason expectedReason)
    {
        var stream = new MemoryStream(invalidFrame);

        var reading = async () => await FrameReader.ReadPayloadsUntilEndOfStream(stream).ToListAsync();

        var failure = await reading.Should().ThrowAsync<InvalidFrameException>();
        failure.Which.Reason.Should().Be(expectedReason);
    }

    [Test]
    public async Task ReadPayloadsUntilEndOfStream_TruncatedFrameAfterValidOne_DeliversTheValidOneAndReportsWhereTheOtherStarts()
    {
        byte[] halfOfHeader = [0x00];
        byte[] validFrameThenHalfOfHeader = [.. FrameWithEndMessage, .. halfOfHeader];
        var stream = new MemoryStream(validFrameThenHalfOfHeader);
        var deliveredPayloads = new List<byte[]>();

        var reading = async () =>
        {
            await foreach (var payload in FrameReader.ReadPayloadsUntilEndOfStream(stream))
                deliveredPayloads.Add(payload);
        };

        var failure = await reading.Should().ThrowAsync<InvalidFrameException>();
        failure.Which.Reason.Should().Be(InvalidFrameReason.TruncatedHeader);
        failure.Which.FrameNumber.Should().Be(2);
        failure.Which.FrameOffset.Should().Be(FrameWithEndMessage.Length);
        failure.Which.Message.Should().Be("Frame 2 at byte offset 5: header is truncated, expected 2 bytes but received 1.");
        deliveredPayloads.Should().ContainSingle().Which.Should().Equal("END"u8.ToArray());
    }
}
