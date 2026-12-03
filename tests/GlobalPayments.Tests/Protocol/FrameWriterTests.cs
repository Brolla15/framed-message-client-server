using GlobalPayments.Protocol;

namespace GlobalPayments.Tests.Protocol;

public class FrameWriterTests
{
    [Test]
    public async Task WriteFrame_EndMessage_WritesBigEndianLengthOfPayloadOnlyFollowedByPayload()
    {
        var endMessage = "END"u8.ToArray();
        var stream = new MemoryStream();

        await FrameWriter.WriteFrame(stream, endMessage);

        stream.ToArray().Should().Equal(0x00, 0x03, 0x45, 0x4E, 0x44);
    }

    [Test]
    public async Task WriteFrame_LongestAllowedPayload_IsReadBackUnchanged()
    {
        var longestAllowedPayload = Enumerable.Repeat((byte)0xC8, 4096).ToArray();
        var stream = new MemoryStream();

        await FrameWriter.WriteFrame(stream, longestAllowedPayload);

        stream.Position = 0;
        var payloadsReadBack = await FrameReader.ReadPayloadsUntilEndOfStream(stream).ToListAsync();
        payloadsReadBack.Should().ContainSingle().Which.Should().Equal(longestAllowedPayload);
    }

    [TestCase(0, TestName = "WriteFrame_EmptyPayload_IsRefusedAndNothingIsWritten")]
    [TestCase(4097, TestName = "WriteFrame_PayloadOf4097Bytes_IsRefusedAndNothingIsWritten")]
    public async Task WriteFrame_PayloadOutsideLimits_IsRefusedAndNothingIsWritten(int payloadLength)
    {
        var payloadOutsideLimits = new byte[payloadLength];
        var stream = new MemoryStream();

        var writing = async () => await FrameWriter.WriteFrame(stream, payloadOutsideLimits);

        await writing.Should().ThrowAsync<ArgumentOutOfRangeException>();
        stream.Length.Should().Be(0);
    }
}
