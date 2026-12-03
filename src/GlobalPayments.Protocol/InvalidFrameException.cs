namespace GlobalPayments.Protocol;

/// <summary>
/// Reports input that breaks the framing rules. Nothing after the broken frame can be trusted, because without a valid
/// length there is no way to tell where the next frame starts.
/// </summary>
public sealed class InvalidFrameException : Exception
{
    private InvalidFrameException(InvalidFrameReason reason, long frameNumber, long frameOffset, string problem)
        : base($"Frame {frameNumber} at byte offset {frameOffset}: {problem}")
    {
        Reason = reason;
        FrameNumber = frameNumber;
        FrameOffset = frameOffset;
    }

    public InvalidFrameReason Reason { get; }

    public long FrameNumber { get; }

    public long FrameOffset { get; }

    /// <summary>
    /// Describes input that ended inside the length prefix, which is different from ending cleanly between two frames.
    /// </summary>
    internal static InvalidFrameException TruncatedHeader(long frameNumber, long frameOffset, int receivedHeaderLength)
    {
        var problem = $"header is truncated, expected {FrameProtocol.HeaderLength} bytes but received {receivedHeaderLength}.";
        return new InvalidFrameException(InvalidFrameReason.TruncatedHeader, frameNumber, frameOffset, problem);
    }

    /// <summary>
    /// Describes input that ended before delivering as many payload bytes as the header announced.
    /// </summary>
    internal static InvalidFrameException TruncatedPayload(
        long frameNumber,
        long frameOffset,
        int announcedPayloadLength,
        int receivedPayloadLength)
    {
        var problem = $"payload is truncated, expected {announcedPayloadLength} bytes but received {receivedPayloadLength}.";
        return new InvalidFrameException(InvalidFrameReason.TruncatedPayload, frameNumber, frameOffset, problem);
    }

    /// <summary>
    /// Describes a frame without content, which the protocol forbids even though its header is readable.
    /// </summary>
    internal static InvalidFrameException ZeroLengthPayload(long frameNumber, long frameOffset)
    {
        const string problem = "payload length is 0, but a payload must not be empty.";
        return new InvalidFrameException(InvalidFrameReason.ZeroLengthPayload, frameNumber, frameOffset, problem);
    }

    /// <summary>
    /// Describes a frame that announces more content than the protocol allows.
    /// </summary>
    internal static InvalidFrameException PayloadTooLong(long frameNumber, long frameOffset, int announcedPayloadLength)
    {
        var problem = $"payload length is {announcedPayloadLength}, but at most {FrameProtocol.MaximumPayloadLength} bytes are allowed.";
        return new InvalidFrameException(InvalidFrameReason.PayloadTooLong, frameNumber, frameOffset, problem);
    }
}
