using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace GlobalPayments.Protocol;

/// <summary>
/// Splits a stream into frames. Works on any stream so the client reads files and the server reads sockets with the very
/// same rules.
/// </summary>
public static class FrameReader
{
    /// <summary>
    /// Delivers payloads one by one in stream order, so that the frames before a broken one can still be processed. The
    /// sequence ends normally only when the stream ends between two frames.
    /// </summary>
    /// <exception cref="InvalidFrameException">The stream contains a malformed or truncated frame.</exception>
    public static async IAsyncEnumerable<byte[]> ReadPayloadsUntilEndOfStream(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var header = new byte[FrameProtocol.HeaderLength];
        var frameNumber = 1L;
        var frameOffset = 0L;

        while (true)
        {
            var receivedHeaderLength = await ReadUntilFullOrEndOfStream(stream, header, cancellationToken);
            var endedBetweenFrames = receivedHeaderLength == 0;
            if (endedBetweenFrames)
                yield break;

            if (receivedHeaderLength < FrameProtocol.HeaderLength)
                throw InvalidFrameException.TruncatedHeader(frameNumber, frameOffset, receivedHeaderLength);

            // Checked before allocating and reading, so a hostile length never costs memory or waiting.
            int announcedPayloadLength = BinaryPrimitives.ReadUInt16BigEndian(header);
            if (announcedPayloadLength < FrameProtocol.MinimumPayloadLength)
                throw InvalidFrameException.ZeroLengthPayload(frameNumber, frameOffset);

            if (announcedPayloadLength > FrameProtocol.MaximumPayloadLength)
                throw InvalidFrameException.PayloadTooLong(frameNumber, frameOffset, announcedPayloadLength);

            var payload = new byte[announcedPayloadLength];
            var receivedPayloadLength = await ReadUntilFullOrEndOfStream(stream, payload, cancellationToken);
            if (receivedPayloadLength < announcedPayloadLength)
                throw InvalidFrameException.TruncatedPayload(frameNumber, frameOffset, announcedPayloadLength, receivedPayloadLength);

            yield return payload;

            frameNumber++;
            frameOffset += FrameProtocol.HeaderLength + announcedPayloadLength;
        }
    }

    /// <summary>
    /// Keeps reading because TCP may deliver any part of a frame per read. Returns how many bytes arrived instead of
    /// throwing, so the caller can tell a clean end from a truncated frame.
    /// </summary>
    private static async Task<int> ReadUntilFullOrEndOfStream(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        return await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
    }
}
