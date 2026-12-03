namespace GlobalPayments.Protocol;

/// <summary>
/// The framing rules shared by the client and the server, kept in one place so both sides cannot drift apart.
/// </summary>
public static class FrameProtocol
{
    public const int HeaderLength = 2;
    public const int MinimumPayloadLength = 1;
    public const int MaximumPayloadLength = 4096;
}
