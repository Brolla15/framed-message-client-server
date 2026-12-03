namespace GlobalPayments.Tests.Protocol;

/// <summary>
/// Delivers a single byte per read, the most fragmented delivery TCP allows, so tests prove that frame reading does not
/// depend on how the network splits the data.
/// </summary>
internal sealed class OneBytePerReadStream(byte[] content) : MemoryStream(content)
{
    /// <summary>
    /// Fragments the read that <see cref="GlobalPayments.Protocol.FrameReader"/> uses.
    /// </summary>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var atMostOneByte = buffer[..Math.Min(1, buffer.Length)];
        return base.ReadAsync(atMostOneByte, cancellationToken);
    }
}
