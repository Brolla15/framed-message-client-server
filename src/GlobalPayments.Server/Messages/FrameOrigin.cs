namespace GlobalPayments.Server.Messages;

/// <summary>
/// Where a message came from, so log lines can point at the exact frame without quoting its content.
/// </summary>
public readonly record struct FrameOrigin(long ConnectionNumber, long FrameNumber)
{
    /// <summary>
    /// Formats the origin the same way in every log line.
    /// </summary>
    public override string ToString()
    {
        return $"connection {ConnectionNumber}, frame {FrameNumber}";
    }
}
