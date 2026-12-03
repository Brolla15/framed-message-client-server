using System.Buffers.Binary;

namespace GlobalPayments.Protocol;

/// <summary>
/// Puts payloads on the wire in the format that <see cref="FrameReader"/> understands.
/// </summary>
public static class FrameWriter
{
    /// <summary>
    /// Sends header and payload in a single write, so a frame is not split into two small network packets. Refuses
    /// payloads that every receiver would have to reject.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The payload length is outside the protocol limits.</exception>
    public static async Task WriteFrame(Stream stream, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(payload.Length, FrameProtocol.MinimumPayloadLength, nameof(payload));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, FrameProtocol.MaximumPayloadLength, nameof(payload));

        var frame = new byte[FrameProtocol.HeaderLength + payload.Length];
        var header = frame.AsSpan(0, FrameProtocol.HeaderLength);
        var payloadPart = frame.AsSpan(FrameProtocol.HeaderLength);
        BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)payload.Length);
        payload.Span.CopyTo(payloadPart);

        await stream.WriteAsync(frame, cancellationToken);
    }
}
